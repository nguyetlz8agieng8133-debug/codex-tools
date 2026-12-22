using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace LocalCodexImport
{
    // Export an allowlist of non-secret facts. Do not read auth.json contents,
    // include file paths, write a transcript or pass through CLI output.
    internal sealed class AccountReport
    {
        internal readonly Desktop App;
        internal readonly bool FilePresent;
        internal readonly DateTime? Changed;
        internal readonly DateTime CheckedAt;
        internal string State { get; private set; }
        internal string Method { get; private set; }
        internal string Mask { get; private set; }
        internal string Plan { get; private set; }
        internal AccountReport(Desktop app,string home)
        {
            App=app; CheckedAt=DateTime.UtcNow; State="unknown";
            var f=new FileInfo(LoginFile.Destination(home));
            FilePresent=f.Exists;
            if(FilePresent) { try { Changed=f.LastWriteTimeUtc; } catch(Exception) { } }
        }
        private static string MaskAddress(string input)
        {
            if(String.IsNullOrEmpty(input)) return null;
            int at=input.IndexOf('@');
            if(at<1 || at>=input.Length-1) return null;
            Func<char,string> first=c=>(c>='A' && c<='Z') || (c>='a' && c<='z') || (c>='0' && c<='9') ? c.ToString() : "*";
            return (at==1?"*":first(input[0]))+"***@"+first(input[at+1])+"***";
        }
        private static string KnownPlan(string value)
        {
            string[] values={"free","go","plus","pro","prolite","pro_lite","team","business","enterprise","edu","education","business_usage_based","enterprise_cbp","plus_business"};
            return values.FirstOrDefault(p=>String.Equals(value,p,StringComparison.OrdinalIgnoreCase));
        }
        private static XElement Decode(string line)
        {
            if(String.IsNullOrEmpty(line) || line.Length>262144 || line[0]!='{') return null;
            try
            {
                using(var reader=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(line),
                    new XmlDictionaryReaderQuotas { MaxDepth=24, MaxStringContentLength=131072,MaxArrayLength=131072 }))
                    return XElement.Load(reader);
            }
            catch(Exception) { return null; }
        }
        internal bool AcceptResponse(string line)
        {
            XElement response=Decode(line);
            if(response==null || (string)response.Element("id")!="2") return false;
            var result=response.Element("result");
            var account=result==null?null:result.Element("account");
            if(account==null) return true;
            if((string)account.Attribute("type")=="null") { State="signed_out"; return true; }
            switch((string)account.Element("type"))
            {
                case "chatgpt":
                case "chatgptAuthTokens":
                    Method="ChatGPT"; Mask=MaskAddress((string)account.Element("email"));
                    Plan=KnownPlan((string)account.Element("planType")); break;
                case "apiKey": case "apikey": Method="API key"; break;
                case "amazonBedrock": Method="Amazon Bedrock"; break;
                case "personalAccessToken": Method="Codex access token"; break;
                case "agentIdentity": Method="Agent identity"; break;
                default: return true;
            }
            State="recognized_locally";
            return true;
        }
        internal string Summary
        {
            get
            {
                if(State=="signed_out") return "本地 Codex 未登录";
                if(State!="recognized_locally") return FilePresent ?
                    "检测到登录文件，未能确认账号" : "未能确认账号，未检测到登录文件";
                return String.Join("  ·  ", new[]{"本地已识别 "+Method,Mask,Plan}.Where(s=>!String.IsNullOrEmpty(s)));
            }
        }
        private static string Stamp(DateTime dt) { return dt.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture); }
        private static string Value(string item)
        {
            if(String.IsNullOrEmpty(item) || !Regex.IsMatch(item,@"\A[a-zA-Z0-9_.:@* -]{1,64}\z")) return "null";
            return "\""+item+"\"";
        }
        internal string ToJson()
        {
            return String.Join("\r\n",new[]{
                "{",
                "  \"report_kind\": \"codex_local_status_v2\",",
                "  \"checked_at_utc\": "+Value(Stamp(CheckedAt))+",",
                "  \"desktop_installed\": "+(App.Installed?"true":"false")+",",
                "  \"desktop_version\": "+Value(App.VersionText)+",",
                "  \"login_file_present\": "+(FilePresent?"true":"false")+",",
                "  \"login_file_modified_utc\": "+(Changed.HasValue?Value(Stamp(Changed.Value)):"null")+",",
                "  \"local_account_status\": "+Value(State)+",",
                "  \"auth_method\": "+Value(Method)+",",
                "  \"masked_email\": "+Value(Mask)+",",
                "  \"plan\": "+Value(Plan)+",",
                "  \"online_verified\": false,",
                "  \"note\": \"仅供核对本机状态，不含登录凭据，不能用于登录。\"",
                "}", ""
            });
        }
        internal void Save(string path)
        {
            string name=Path.GetFileName(path);
            if(!name.EndsWith(".json",StringComparison.OrdinalIgnoreCase) ||
                name.Equals("auth.json",StringComparison.OrdinalIgnoreCase) || name.Contains(":"))
                throw new ImportProblem("请选择其他报告文件名，不能保存为 auth.json。");
            if(File.Exists(path)) throw new ImportProblem("为避免覆盖其他文件，请为报告更换一个文件名。");
            using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false))) w.Write(ToJson());
        }

        internal void ClassifyLoginStatus(int code,string output)
        {
            foreach(string line in output.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                if(code==0 && line.StartsWith("Logged in using ChatGPT",StringComparison.OrdinalIgnoreCase))
                    { State="recognized_locally"; Method="ChatGPT"; return; }
                if(code==0 && line.StartsWith("Logged in using an API key",StringComparison.OrdinalIgnoreCase))
                    { State="recognized_locally"; Method="API key"; return; }
                if(code!=0 && line.Trim().Equals("Not logged in",StringComparison.OrdinalIgnoreCase))
                    { State="signed_out"; return; }
            }
        }
        private void CheckMethod(string home)
        {
            try
            {
                var launch=new ProcessStartInfo(App.CliPath,"login status") {
                    UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Environment.SystemDirectory,
                    RedirectStandardOutput=true, RedirectStandardError=true, RedirectStandardInput=true
                };
                launch.EnvironmentVariables["CODEX_HOME"]=home;
                using(var child=Process.Start(launch))
                {
                    if(child==null) return;
                    child.StandardInput.Close();
                    var stdout=child.StandardOutput.ReadToEndAsync();
                    var stderr=child.StandardError.ReadToEndAsync();
                    if(!child.WaitForExit(5000)) { child.Kill(); return; }
                    if(Task.WaitAll(new Task[]{stdout,stderr},1000))
                        ClassifyLoginStatus(child.ExitCode,stdout.Result+"\n"+stderr.Result);
                }
            }
            catch(Exception) { }
        }

        // Only run after the user requests a local status check. The transport is a
        // private stdio pipe. The request explicitly does not force a token refresh.
        internal static AccountReport Read(Desktop app,string home)
        {
            var report=new AccountReport(app,home);
            if(String.IsNullOrEmpty(app.CliPath)) return report;
            var start=new ProcessStartInfo(app.CliPath,"app-server --listen stdio://") {
                UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Environment.SystemDirectory,
                RedirectStandardOutput=true, RedirectStandardError=true, RedirectStandardInput=true,
                StandardOutputEncoding=new UTF8Encoding(false)
            };
            start.EnvironmentVariables["CODEX_HOME"]=home;
            using(var proc=new Process {StartInfo=start})
            {
                bool launched=false;
                try
                {
                    launched=proc.Start();
                    if(!launched) return report;
                    proc.ErrorDataReceived+=delegate {};
                    proc.BeginErrorReadLine();
                    var sw=Stopwatch.StartNew();
                    proc.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"local_codex_setup\",\"title\":\"Local setup\",\"version\":\"2.0.0\"},\"capabilities\":{}}}");
                    proc.StandardInput.Flush();
                    bool initialized=false;
                    for(int i=0;i<80 && sw.ElapsedMilliseconds<9000;i++)
                    {
                        Task<string> next=proc.StandardOutput.ReadLineAsync();
                        if(!next.Wait(Math.Max(1,9000-(int)sw.ElapsedMilliseconds))) break;
                        string line=next.Result;
                        if(line==null) break;
                        if(!initialized)
                        {
                            XElement msg=Decode(line);
                            if(msg==null || (string)msg.Element("id")!="1") continue;
                            if(msg.Element("result")==null) break;
                            initialized=true;
                            proc.StandardInput.WriteLine("{\"method\":\"initialized\",\"params\":{}}");
                            proc.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/read\",\"params\":{\"refreshToken\":false}}");
                            proc.StandardInput.Flush();
                        }
                        else if(report.AcceptResponse(line)) break;
                    }
                }
                catch(Exception) { }
                finally
                {
                    if(launched)
                    {
                        try { proc.StandardInput.Close(); } catch(Exception) { }
                        try { if(!proc.WaitForExit(1200)) proc.Kill(); } catch(Exception) { }
                    }
                }
            }
            if(report.State=="unknown") report.CheckMethod(home);
            return report;
        }
    }
}
