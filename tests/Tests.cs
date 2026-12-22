using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using LocalCodexImport;
public class Tests
{
    static int count;
    static int failures;
    static string root, home, sample;
    static string valid = "{\"auth_mode\":\"chatgpt\",\"OPENAI_API_KEY\":null,\"tokens\":{\"id_token\":\"fixture.only.invalid\",\"access_token\":\"fake-local-test-access\",\"refresh_token\":\"fake-local-test-refresh\",\"account_id\":\"synthetic\"},\"last_refresh\":\"2026-12-18T04:00:00Z\"}";
    static void Check(bool ok,string name)
    {
        count++; if(!ok) failures++;
        Console.WriteLine((ok ? "ok  " : "FAIL ")+name);
    }
    static void Reject(string body,string name)
    {
        string src=Path.Combine(root,"bad.json");
        File.WriteAllText(src,body);
        try { LoginFile.ReadSelected(src,home); Check(false,name); }
        catch(ImportProblem e) { Check(!e.Message.Contains("fake-local"),name); }
    }
    static void Prepare(Control c)
    {
        IntPtr h=c.Handle;
        foreach(Control child in c.Controls) Prepare(child);
    }
    static void Snapshot(Form f,string filename)
    {
        Prepare(f);
        using(var image=new Bitmap(f.Width,f.Height))
        {
            f.DrawToBitmap(image,new Rectangle(0,0,f.Width,f.Height));
            image.Save(Path.Combine(root,filename+".png"),ImageFormat.Png);
        }
    }
    static void Gui(float dpi, string label)
    {
        string target=Path.Combine(root,label,".codex");
        using(var form=new ImportWindow(target,dpi))
        {
            form.CreateControl();
            form.PerformLayout();
            Snapshot(form,label+"-start");
            Check(!form.apply.Enabled && !Directory.Exists(target),"no write on startup "+label);
            Check(form.area.AllowDrop && form.file.AllowDrop && form.hint.AllowDrop && form.choose.AllowDrop,"drop registration "+label);
            var data=new DataObject(DataFormats.FileDrop,new string[]{sample});
            var drop=new DragEventArgs(data,0,0,0,DragDropEffects.Copy,DragDropEffects.None);
            typeof(Control).GetMethod("OnDragEnter",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(form.file,new object[]{drop});
            Check(drop.Effect==DragDropEffects.Copy,"drag onto inner label "+label);
            typeof(Control).GetMethod("OnDragDrop",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(form.file,new object[]{drop});
            Check(form.apply.Enabled && !Directory.Exists(target),"select only "+label);
            Snapshot(form,label+"-ready");
            form.SelectFile(Path.Combine(root,"bad.json"));
            Check(!form.apply.Enabled && !Directory.Exists(target),"invalid clears prior selection "+label);
            Snapshot(form,label+"-invalid");
            form.SelectFile(sample);
            form.Commit();
            Check(File.ReadAllText(LoginFile.Destination(target))==valid && form.area.Completed,"first import "+label);
            Check(!form.area.AllowDrop && !form.file.AllowDrop,"no further drops after import "+label);
            Snapshot(form,label+"-success");
        }
    }
    static void NewFlow(float dpi,string label)
    {
        string target=Path.Combine(root,label,"新用户",".codex");
        Desktop app=new Desktop("26.1215.8310.0",null);
        using(var f=new ImportWindow(target,dpi))
        {
            f.CreateControl(); f.PerformLayout();
            Check(f.install.Text=="一键安装" && f.install.Enabled,"fresh install enabled "+label);
            f.BeginInstall();
            Check(!f.install.Enabled && !f.paste.Enabled && !f.export.Enabled && !f.apply.Enabled,"lock duplicates while installing "+label);
            f.Receive(null,valid);
            Snapshot(f,label+"-busy");
            f.FinishInstall(new InstallResult(Desktop.Missing,"安装未完成（0x80070000），可改用微软商店。",false));
            Check(!f.apply.Enabled && f.paste.Enabled && f.install.Text=="重试安装","failure allows retry without mutating login "+label);
            Snapshot(f,label+"-error");
            f.BeginInstall();
            f.FinishInstall(new InstallResult(app,null,false));
            Check(f.install.Text=="已安装" && !f.install.Enabled && f.choose.Enabled && !Directory.Exists(target),"successful install unlocks selection "+label);
            f.Receive(new string[]{sample},null);
            Check(f.apply.Enabled && f.file.Text==Path.GetFileName(sample),"pasted file accepted "+label);
            f.Receive(new string[]{sample,sample},null);
            Check(!f.apply.Enabled,"multiple pasted files rejected "+label);
            f.Receive(null,"{\"unknown\":\"fake-local-test\"}");
            Check(!f.apply.Enabled && !f.status.Text.Contains("fake-local"),"reject invalid pasted text privately "+label);
            f.Receive(null,"\ufeff"+valid);
            Check(f.apply.Enabled && !Directory.Exists(target) && !f.file.Text.Contains("fake-local"),"paste JSON text no write before click "+label);
            Snapshot(f,label+"-pasted");
            f.Commit();
            Check(File.ReadAllText(LoginFile.Destination(target))==valid,"pasted text committed "+label);
            Check(!f.paste.Enabled && !f.paste.AllowDrop && f.export.Enabled && f.apply.Text=="打开 Codex","finished pasted import "+label);
            var report=AccountReport.Read(app,target);
            Check(report.FilePresent && report.State=="unknown","no CLI never implies sign-in "+label);
            Check(!report.AcceptResponse("{\"method\":\"unrelated\"}"),"report ignores notifications "+label);
            Check(report.AcceptResponse("{\"id\":2,\"result\":{\"account\":{\"type\":\"chatgpt\",\"email\":\"sample@example.invalid\",\"planType\":\"plus\",\"token\":\"private-marker\"}}}"),"account response parsed "+label);
            Check(report.Method=="ChatGPT" && report.Mask=="s***@e***" && report.Plan=="plus","account mask, plan and method "+label);
            f.ShowReport(report);
            Snapshot(f,label+"-reported");
            var path=Path.Combine(root,label,"report.json");
            report.Save(path);
            string json=File.ReadAllText(path);
            Check(json.Contains("recognized_locally") && json.Contains("s***@e***") && json.Contains("\"online_verified\": false"),"status report usable "+label);
            Check(!json.Contains("sample@") && !json.Contains("example.invalid") && !json.Contains("fake-local") &&
                  !json.Contains("private-marker") && !json.Contains("tokens") && !json.Contains("synthetic") && !json.Contains(root),"no identifying details, secrets or paths in report "+label);
            try {report.Save(path);Check(false,"no overwrite "+label);}catch(ImportProblem) { Check(json==File.ReadAllText(path),"no overwrite "+label); }
            try {report.Save(LoginFile.Destination(target));Check(false,"protect auth "+label);}catch(ImportProblem){Check(valid==File.ReadAllText(LoginFile.Destination(target)),"protect auth "+label);}
            try {LoginFile.FromText(json);Check(false,"report is not a login file "+label);}catch(ImportProblem e){Check(e.Message.Contains("状态报告"),"report is not a login file "+label);}
        }
    }
    static void Installer()
    {
        var installed=new Desktop("26.1215.8310.0",null);
        int lookups=0, runs=0;
        Func<string> winget=()=>@"C:\Test\winget.exe";
        Func<System.Diagnostics.ProcessStartInfo,int?> go=start=>{runs++;return 0;};
        Action wait=()=>{};
        var r=Desktop.InstallCore(()=>installed,winget,go,wait);
        Check(r.App.Installed && runs==0,"existing package is not reinstalled");
        r=Desktop.InstallCore(()=>Desktop.Missing,()=>null,go,wait);
        Check(r.Fallback && !r.App.Installed && runs==0,"WinGet missing opens Store fallback");
        r=Desktop.InstallCore(()=>++lookups>=4?installed:Desktop.Missing,winget,go,wait);
        Check(r.App.Installed && lookups==4 && runs==1,"delayed package registration rechecked");
        r=Desktop.InstallCore(()=>Desktop.Missing,winget,go,wait);
        Check(!r.App.Installed && r.Note.Contains("尚未检测") && runs==2,"success exit alone is not installation");
        r=Desktop.InstallCore(()=>Desktop.Missing,winget,p=>unchecked((int)0x80070005),wait);
        Check(!r.App.Installed && r.Note.Contains("80070005"),"install error code reported");
        r=Desktop.InstallCore(()=>Desktop.Missing,winget,p=>(int?)null,wait);
        Check(!r.App.Installed && r.Note.Contains("后台"),"timeout is not success");
        r=Desktop.InstallCore(()=>Desktop.Missing,winget,p=>{throw new IOException();},wait);
        Check(r.Fallback && !r.App.Installed,"launch error offers Store");
    }
    static void Reports()
    {
        var noapp=AccountReport.Read(Desktop.Missing,Path.Combine(root,"noapp"));
        Check(!noapp.FilePresent && noapp.State=="unknown" && !noapp.App.Installed,"unknown without installed client");
        noapp.AcceptResponse("{\"id\":2,\"result\":{\"account\":null}}");
        Check(noapp.State=="signed_out","local signed-out state");
        var bad=new AccountReport(Desktop.Missing,home);
        bad.AcceptResponse("{\"id\":2,\"result\":{\"account\":{\"type\":\"chatgpt\",\"email\":\"not-email\",\"planType\":\"private-marker\"}}}");
        Check(bad.Mask==null && bad.Plan==null && !bad.ToJson().Contains("private-marker"),"discard unknown plan or malformed email");
        var cli=new AccountReport(Desktop.Missing,home);
        cli.ClassifyLoginStatus(0,"Logged in using an API key - private-marker");
        Check(cli.Method=="API key" && !cli.ToJson().Contains("private-marker"),"discard CLI details");
        var some=new AccountReport(Desktop.Missing,home);
        some.ClassifyLoginStatus(1,"network error");
        Check(some.State=="unknown","CLI failure isn't sign-out");
        try {LoginFile.FromText(new string('X',1024*1024+1));Check(false,"oversize clipboard");}catch(ImportProblem){Check(true,"oversize clipboard");}
        try {LoginFile.FromText(" ");Check(false,"empty clipboard");}catch(ImportProblem){Check(true,"empty clipboard");}
        var launch=Desktop.InstallCommand(@"C:\WindowsApps\winget.exe");
        Check(launch.Arguments.StartsWith("install --id 9PLM9XGG6VKS --exact --source msstore --no-upgrade") &&
            launch.Arguments.Contains("--disable-interactivity") && !launch.UseShellExecute && launch.CreateNoWindow,"fixed Store ID, source and no shell");
    }
    [STAThread]
    public static int Main(string[] args)
    {
        root=Path.Combine(Path.GetTempPath(),"CodexImporter-tests-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        home=LoginFile.Home(null,Path.Combine(root,"fresh"));
        sample=Path.Combine(root,"login-export-test.json");
        File.WriteAllText(sample,valid,new UTF8Encoding(true));
        var b=LoginFile.ReadSelected(sample,home);
        Check(Encoding.UTF8.GetString(b)==valid,"UTF-8 BOM removed, original JSON preserved");
        Check(!Directory.Exists(home) && home.EndsWith(@"\fresh\.codex"),"fresh user without Codex");
        Check(LoginFile.Home(Path.Combine(root,"custom"),root)==Path.Combine(root,"custom"),"custom CODEX_HOME");
        try {LoginFile.Home(Path.GetPathRoot(root),root);Check(false,"reject root");} catch(ImportProblem) {Check(true,"reject root");}
        try {LoginFile.Home(@"\\invalid\share",root);Check(false,"reject UNC");} catch(ImportProblem) {Check(true,"reject UNC");}
        Reject("","empty"); Reject(new String(' ',1024*1024+1),"size limit");
        Reject("[{\"type\":\"codex\"}]","flat account list");
        Reject("{\"a\":1}","not a login file");
        Reject(valid.Replace("fake-local-test-access","****...****"),"masked values");
        Reject(valid.Replace("fake-local-test-refresh",""),"missing refresh");
        Reject(valid.Replace("fake-local-test-access","masked token"),"whitespace");
        Reject(valid.Replace("id_token","wrong_field"),"missing ID");
        Reject(valid.Replace("openai","oops").Replace("\"chatgpt\"","\"apikey\""),"wrong auth mode");
        Reject(valid.Replace("null","\"fake-local-key\""),"mixed key and login");
        Reject(valid.Replace("\"tokens\":","\"tokens\":{},\"tokens\":"),"duplicate keys");
        Reject(valid.Replace("\"tokens\":","\"other_sessions\":[{}],\"tokens\":"),"multi-session export");
        Reject(valid.Replace("null,","null,,"),"invalid JSON delimiter");
        Reject(valid.Replace("null,","null "),"missing comma");
        Reject(valid+"{}","extra JSON data");
        Reject(valid.Substring(0,valid.Length-1)+",}","trailing comma");
        Reject(valid.Replace("2026-12-18T04:00:00Z","2026-**-**"),"masked time");
        Reject(valid.Replace("\"synthetic\"","\"synthetic\",   "),"nested trailing comma");
        File.WriteAllText(Path.Combine(root,"escaped.json"),valid.Replace("\"synthetic\"","\"synthetic\\\"}[]{,}\""));
        Check(LoginFile.ReadSelected(Path.Combine(root,"escaped.json"),home).Length>0,"escaped delimiters in JSON strings");
        File.WriteAllText(Path.Combine(root,"old-style.json"),valid.Replace("\"auth_mode\":\"chatgpt\",",""));
        Check(LoginFile.ReadSelected(Path.Combine(root,"old-style.json"),home).Length>0,"official format without explicit auth_mode");
        Reject("{broken}","incomplete JSON");
        Check(!Directory.Exists(home),"invalid files leave no directory");
        string dest=LoginFile.Destination(home);
        bool warning;
        Check(LoginFile.Install(b,home,false,out warning)==null && !warning && File.ReadAllText(dest)==valid,"first run creates directory and imports");
        var acl=File.GetAccessControl(dest);
        Check(acl.AreAccessRulesProtected && acl.GetAccessRules(true,true,typeof(SecurityIdentifier)).Count==2,"private ACL");
        Check(Directory.GetFiles(home).Length==1,"no temporary copies");
        try { LoginFile.ReadSelected(dest,home); Check(false,"self-copy"); } catch(ImportProblem) {Check(true,"self-copy");}
        string changed=valid.Replace("fake-local-test-access","second-test-session");
        string alternate=Path.Combine(root,"another.json");
        File.WriteAllText(alternate,changed);
        var c=LoginFile.ReadSelected(alternate,home);
        try {LoginFile.Install(c,home,false,out warning);Check(false,"overwrite blocked");}
        catch(ImportProblem) {Check(File.ReadAllText(dest)==valid && Directory.GetFiles(home).Length==1,"overwrite blocked");}
        string backup=LoginFile.Install(c,home,true,out warning);
        Check(!warning,"secured backup without warnings");
        Check(File.ReadAllText(backup)==valid && File.ReadAllText(dest)==changed,"replace and backup");
        Check(File.GetAccessControl(backup).AreAccessRulesProtected && File.GetAccessControl(dest).AreAccessRulesProtected,"backup permissions");
        File.SetAttributes(dest,FileAttributes.ReadOnly);
        try {LoginFile.Install(b,home,true,out warning);Check(false,"read-only protection");}
        catch(ImportProblem) {Check(File.ReadAllText(dest)==changed,"read-only protection");}
        finally {File.SetAttributes(dest,FileAttributes.Normal);}
        Check(File.ReadAllText(sample)==valid,"input stays intact");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Gui(1f,"default");
        Gui(1.5f,"large");
        NewFlow(1.0f,"standard2");
        NewFlow(1.5f,"large2");
        Reports();
        Installer();
        Console.WriteLine("TOTAL "+count+" FAILED "+failures);
        return failures;
    }
}
