using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace LocalCodexImport
{
    internal sealed class Desktop
    {
        internal const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
        internal const string StoreId = "9PLM9XGG6VKS";
        internal const string StoreUrl = "https://apps.microsoft.com/detail/" + StoreId;
        internal const string InstallArgs = "install --id " + StoreId +
            " --exact --source msstore --no-upgrade --silent --accept-source-agreements --accept-package-agreements --disable-interactivity";
        internal readonly string VersionText;
        internal readonly string CliPath;
        internal bool Installed { get { return VersionText != null; } }
        internal Desktop(string version, string cli) { VersionText = version; CliPath = cli; }
        internal static Desktop Missing { get { return new Desktop(null,null); } }

        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        private static extern int GetPackagesByPackageFamily(string family, ref uint count,
            [Out] IntPtr[] names, ref uint chars, IntPtr buffer);
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        private static extern int GetPackagePathByFullName(string fullName, ref uint chars, StringBuilder path);

        private static string[] Registered()
        {
            uint count=0, chars=0;
            int rc=GetPackagesByPackageFamily(Family,ref count,null,ref chars,IntPtr.Zero);
            if (rc!=122 || count==0 || count>128 || chars==0 || chars>65536) return new string[0];
            var names=new IntPtr[count];
            IntPtr buffer=Marshal.AllocHGlobal((int)chars*2);
            try
            {
                if (GetPackagesByPackageFamily(Family,ref count,names,ref chars,buffer)!=0) return new string[0];
                string[] result=new string[count];
                for(int i=0;i<count;i++) result[i]=Marshal.PtrToStringUni(names[i]);
                return result;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private static string VerifiedRoot(string fullName)
        {
            // Resolve executable paths through the package API, never from a registry-supplied
            // executable, the working directory, a pasted path or an arbitrary PATH entry.
            try
            {
                uint chars=0;
                if(GetPackagePathByFullName(fullName,ref chars,null)!=122 || chars<3 || chars>32767) return null;
                var output=new StringBuilder((int)chars);
                if(GetPackagePathByFullName(fullName,ref chars,output)!=0) return null;
                string path=output.ToString();
                if(!Path.IsPathRooted(path) || path.StartsWith(@"\\") ||
                    !String.Equals(Path.GetFileName(path),fullName,StringComparison.OrdinalIgnoreCase)) return null;
                return path;
            }
            catch(Exception) { return null; }
        }

        private static Desktop Best(string[] packages)
        {
            Version highest=null;
            string latest=null;
            foreach(string name in packages)
            {
                if(String.IsNullOrEmpty(name)) continue;
                string[] parts=name.Split('_');
                Version ver;
                if(parts.Length!=5 || parts[0]!="OpenAI.Codex" || parts[3]!="" || parts[4]!="2p2nqsd0c76g0" ||
                    !(parts[2]=="x64" || parts[2]=="arm64" || parts[2]=="x86" || parts[2]=="neutral") ||
                    !Version.TryParse(parts[1],out ver) || (highest!=null && ver<=highest)) continue;
                highest=ver; latest=name;
            }
            if(latest==null) return Missing;
            string root=VerifiedRoot(latest);
            string cli=root==null ? null : Path.Combine(root,@"app\resources\codex.exe");
            return new Desktop(highest.ToString(),File.Exists(cli)?cli:null);
        }
        internal static Desktop Detect()
        {
            try
            {
                var desktop=Best(Registered());
                if(desktop.Installed) return desktop;
            }
            catch(Exception) { }
            try
            {
                using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
                    if(key!=null) return Best(key.GetSubKeyNames());
            }
            catch(Exception) { }
            return Missing;
        }
        internal static string FindWinGet()
        {
            string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach(string folder in new[]{local, Path.Combine(profile,@"AppData\Local")})
            {
                if(String.IsNullOrWhiteSpace(folder) || !Path.IsPathRooted(folder)) continue;
                string alias=Path.Combine(folder,@"Microsoft\WindowsApps\winget.exe");
                if(File.Exists(alias)) return alias;
            }
            return null;
        }
        internal static void OpenStore()
        {
            Process.Start(new ProcessStartInfo(StoreUrl){UseShellExecute=true});
        }
        internal static void Launch()
        {
            string explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            Process.Start(new ProcessStartInfo(explorer,@"shell:AppsFolder\"+Family+"!App"){UseShellExecute=false});
        }
        internal static ProcessStartInfo InstallCommand(string winget)
        {
            return new ProcessStartInfo(winget,InstallArgs) {
                UseShellExecute=false, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden,
                WorkingDirectory=Environment.SystemDirectory
            };
        }
        private static int? RunWinGet(ProcessStartInfo start)
        {
            using(var proc=Process.Start(start))
            {
                if(proc==null) throw new IOException();
                if(!proc.WaitForExit(25*60*1000)) return null;
                return proc.ExitCode;
            }
        }
        internal static InstallResult Install()
        {
            return InstallCore(Detect,FindWinGet,RunWinGet,()=>Thread.Sleep(600));
        }
        internal static InstallResult InstallCore(Func<Desktop> getApp,Func<string> getWinGet,
            Func<ProcessStartInfo,int?> run,Action pause)
        {
            Desktop current=getApp();
            if(current.Installed) return new InstallResult(current,null,false);
            string winget=getWinGet();
            if(winget==null) return new InstallResult(Missing,"本机未找到 WinGet，请在微软商店中完成安装。",true);
            try
            {
                int? result=run(InstallCommand(winget));
                if(!result.HasValue)
                    return new InstallResult(getApp(),"安装仍可能在后台进行，请稍后点「重新检测」。",false);
                int exit=result.Value;
                for(int attempt=0;attempt<(exit==0?15:3);attempt++)
                {
                    current=getApp();
                    if(current.Installed) return new InstallResult(current,null,false);
                    pause();
                }
                string msg=exit==0 ? "安装命令已完成，尚未检测到应用。请稍后重新检测。" :
                    "安装未完成（0x"+unchecked((uint)exit).ToString("X8",CultureInfo.InvariantCulture)+"），可改用微软商店。";
                return new InstallResult(Missing,msg,false);
            }
            catch(Exception) { return new InstallResult(getApp(),"无法启动 WinGet，请在微软商店中完成安装。",true); }
        }
    }
    internal sealed class InstallResult
    {
        internal readonly Desktop App;
        internal readonly string Note;
        internal readonly bool Fallback;
        internal InstallResult(Desktop app,string note,bool fallback) { App=app; Note=note; Fallback=fallback; }
    }
}
