using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Runtime.Serialization.Json;
using System.Security.AccessControl;
using System.Security.Principal;

namespace LocalCodexImport
{
    // Only human-readable, fixed messages cross the UI boundary.
    internal sealed class ImportProblem : Exception
    {
        internal ImportProblem(string reason) : base(reason) {}
    }

    internal static class LoginFile
    {
        private const int MaxBytes = 1024 * 1024;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        internal static string Home(string configured, string profile)
        {
            string path = String.IsNullOrWhiteSpace(configured) ?
                Path.Combine(profile, ".codex") : configured.Trim();
            if (path.Length < 3 || path[1] != ':' || (path[2] != '\\' && path[2] != '/') ||
                path.IndexOf(':', 2) >= 0 || !Char.IsLetter(path[0]))
                throw new ImportProblem("请把 CODEX_HOME 设为本机的完整目录路径。");
            path = Path.GetFullPath(path);
            if (new DirectoryInfo(path).Parent == null)
                throw new ImportProblem("请将 CODEX_HOME 指向个人目录下的文件夹，避免使用磁盘根目录。");
            if (new DriveInfo(Path.GetPathRoot(path)).DriveType != DriveType.Fixed)
                throw new ImportProblem("请将 CODEX_HOME 指向本机硬盘上的目录。");
            return path;
        }

        internal static string Destination(string home) { return Path.Combine(home, "auth.json"); }

        private static void CheckHome(string home)
        {
            for (DirectoryInfo dir = new DirectoryInfo(home); dir != null; dir = dir.Parent)
                if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new ImportProblem("目标路径含有链接或重定向目录。请选用本机普通目录。");
        }

        internal static bool IsExisting(string home)
        {
            CheckHome(home);
            string path = Destination(home);
            if (Directory.Exists(path)) throw new ImportProblem("目标 auth.json 是文件夹，无法写入。");
            if (!File.Exists(path)) return false;
            FileAttributes attrs = File.GetAttributes(path);
            if ((attrs & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0)
                throw new ImportProblem("现有 auth.json 是链接或只读文件，未覆盖。");
            return true;
        }

        // Keep the exported document intact. Never try to reconstruct tokens from
        // a dashboard export or to resolve an arbitrary JSON type into a CLR class.
        private static XElement SingleField(XElement obj, string key, string type)
        {
            var matches = obj.Elements(key).Take(2).ToArray();
            if (matches.Length != 1 || (string)matches[0].Attribute("type") != type)
                throw new ImportProblem("格式不匹配。请重新导出单个账号的“官方 auth.json”。");
            return matches[0];
        }

        // The .NET Framework JSON reader accepts a trailing comma and can stop
        // silently at the first of two concatenated documents. Check the framing
        // before using the framework reader to check properties and types.
        private static void CheckFraming(string text)
        {
            int depth = 0;
            bool quoted = false;
            char previous = '\0';
            for (int i=0; i<text.Length; i++)
            {
                char ch = text[i];
                if (quoted)
                {
                    if (ch == '\\') i++;
                    else if (ch == '"') quoted = false;
                    else if (ch < 32) throw new FormatException();
                    continue;
                }
                if (ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n') continue;
                if (ch == '"') quoted = true;
                else if (ch == '{' || ch == '[') depth++;
                else if (ch == '}' || ch == ']')
                {
                    if (previous == ',') throw new FormatException();
                    depth--;
                    if (depth < 0 || (depth == 0 && i != text.Length-1)) throw new FormatException();
                }
                previous = ch;
            }
            if (quoted || depth != 0) throw new FormatException();
        }

        private static void Validate(string json)
        {
            string s = json.Trim();
            if (s.StartsWith("[", StringComparison.Ordinal))
                throw new ImportProblem("这是列表格式。请选一个账号，导出“官方 auth.json”。");
            if (!s.StartsWith("{", StringComparison.Ordinal) || !s.EndsWith("}", StringComparison.Ordinal))
                throw new ImportProblem("文件内容不是完整的 JSON 对象，请重新选择。");
            try
            {
                CheckFraming(s);
                var limits = new XmlDictionaryReaderQuotas {
                    MaxDepth = 32, MaxStringContentLength = MaxBytes, MaxArrayLength = MaxBytes,
                    MaxNameTableCharCount = 32768, MaxBytesPerRead = 8192
                };
                XElement root;
                using (var r = JsonReaderWriterFactory.CreateJsonReader(StrictUtf8.GetBytes(json), limits))
                    root = XDocument.Load(r, LoadOptions.None).Root;
                if (root == null || (string)root.Attribute("type") != "object")
                    throw new ImportProblem("请选择单个账号的官方 auth.json 文件。");
                if (root.Element("report_kind") != null)
                    throw new ImportProblem("这是一份状态报告，不能用于登录。请换用官方 auth.json。");
                foreach (XElement obj in root.DescendantsAndSelf().Where(e => (string)e.Attribute("type") == "object"))
                    if (obj.Elements().GroupBy(e => (string)e.Attribute("item") ?? e.Name.ToString()).Any(g => g.Count() > 1))
                        throw new ImportProblem("文件里有重复的字段，请重新导出官方 auth.json。");
                if (root.Element("auth_mode") != null && SingleField(root, "auth_mode", "string").Value != "chatgpt")
                    throw new ImportProblem("仅支持 ChatGPT 账号导出的官方 auth.json。");
                if (root.Element("OPENAI_API_KEY") != null && !String.IsNullOrWhiteSpace(root.Element("OPENAI_API_KEY").Value))
                    throw new ImportProblem("文件中带有 API 密钥。请改选 ChatGPT 账号的官方 auth.json。");
                if (root.Element("other_sessions") != null && root.Element("other_sessions").HasElements)
                    throw new ImportProblem("文件包含多个登录会话，请只导出一个账号。");
                XElement last = root.Element("last_refresh");
                if (last != null && (string)last.Attribute("type") != "null")
                {
                    DateTimeOffset parsed;
                    if ((string)last.Attribute("type") != "string" || !last.Value.Contains("T") ||
                        !DateTimeOffset.TryParse(last.Value, System.Globalization.CultureInfo.InvariantCulture,
                            System.Globalization.DateTimeStyles.None, out parsed))
                        throw new ImportProblem("登录文件中的刷新时间无效，请重新导出官方 auth.json。");
                }
                XElement tokens = SingleField(root, "tokens", "object");
                foreach (string key in new string[] { "id_token", "access_token", "refresh_token" })
                {
                    string token = SingleField(tokens, key, "string").Value;
                    if (String.IsNullOrWhiteSpace(token) || token.Length < 8 || token.Contains("*") ||
                        token.Contains("…") || token.Contains("...") || token.Any(Char.IsWhiteSpace))
                        throw new ImportProblem("凭据为空、被遮挡或不完整。请选择原始导出文件。");
                    if (key == "id_token" && (token.Split('.').Length != 3 || token.Split('.').Any(p => p.Length == 0)))
                        throw new ImportProblem("登录信息不完整，请重新导出官方 auth.json。");
                }
            }
            catch (ImportProblem) { throw; }
            catch (Exception) { throw new ImportProblem("无法解析该 JSON。请使用完整、未修改的官方 auth.json。"); }
        }

        internal static byte[] FromText(string json)
        {
            if (String.IsNullOrWhiteSpace(json))
                throw new ImportProblem("请先复制一个 JSON 文件或完整的官方 JSON 文本。");
            if (json.Length > MaxBytes)
                throw new ImportProblem("内容超过 1 MB，请检查导出格式。");
            json = json.TrimStart('\uFEFF');
            if (StrictUtf8.GetByteCount(json) > MaxBytes)
                throw new ImportProblem("内容超过 1 MB，请检查导出格式。");
            Validate(json);
            return StrictUtf8.GetBytes(json);
        }

        internal static byte[] ReadSelected(string path, string home)
        {
            if (String.IsNullOrWhiteSpace(path) || !String.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
                throw new ImportProblem("请选择扩展名为 .json 的文件。");
            path = Path.GetFullPath(path);
            if (String.Equals(path, Destination(home), StringComparison.OrdinalIgnoreCase))
                throw new ImportProblem("选中的就是目标文件，无需重复导入。");
            if (path.StartsWith(@"\\") || new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network)
                throw new ImportProblem("请先把文件保存到本机或 U 盘，再选择文件。");
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new ImportProblem("请选择本机或 U 盘上的普通 JSON 文件。");
            byte[] bytes;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (f.Length < 2 || f.Length > MaxBytes)
                    throw new ImportProblem("文件为空或超过 1 MB，请检查导出格式。");
                bytes = new byte[(int)f.Length];
                int total = 0;
                while (total < bytes.Length)
                {
                    int n = f.Read(bytes, total, bytes.Length - total);
                    if (n <= 0) throw new ImportProblem("文件读取不完整，请重新选择。");
                    total += n;
                }
            }
            try
            {
                int offset = bytes.Length >= 3 && bytes[0] == 239 && bytes[1] == 187 && bytes[2] == 191 ? 3 : 0;
                string json = StrictUtf8.GetString(bytes, offset, bytes.Length - offset);
                return FromText(json);
            }
            catch (DecoderFallbackException) { throw new ImportProblem("请使用 UTF-8 编码的官方 JSON 导出文件。"); }
            finally { Array.Clear(bytes, 0, bytes.Length); }
        }

        private static FileSecurity PrivateFileSecurity()
        {
            var security = new FileSecurity();
            security.SetAccessRuleProtection(true, false);
            using (var user = WindowsIdentity.GetCurrent())
                security.AddAccessRule(new FileSystemAccessRule(user.User, FileSystemRights.FullControl, AccessControlType.Allow));
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
                FileSystemRights.FullControl, AccessControlType.Allow));
            return security;
        }

        internal static string Install(byte[] validated, string home, bool replaceConfirmed, out bool permissionsWarning)
        {
            permissionsWarning = false;
            if (validated == null || validated.Length == 0) throw new ImportProblem("请先选择文件。");
            string target = Destination(home);
            bool exists = IsExisting(home);
            if (exists && !replaceConfirmed) throw new ImportProblem("此处已有登录文件，尚未覆盖。");
            Directory.CreateDirectory(home);
            CheckHome(home);
            string suffix = Guid.NewGuid().ToString("N");
            string temp = Path.Combine(home, ".auth-" + suffix + ".tmp");
            string backup = null;
            bool ownTemp = false;
            try
            {
                using (var f = new FileStream(temp, FileMode.CreateNew, FileSystemRights.Write, FileShare.None,
                    4096, FileOptions.WriteThrough, PrivateFileSecurity()))
                {
                    ownTemp = true;
                    f.Write(validated, 0, validated.Length);
                    f.Flush(true);
                }
                if (exists)
                {
                    backup = Path.Combine(home, "auth.previous-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + suffix.Substring(0,6) + ".bak");
                    if (!IsExisting(home)) throw new ImportProblem("原文件已变动，请重试。");
                    File.Replace(temp, target, backup, false);
                }
                else File.Move(temp, target);
                ownTemp = false;
                if (exists)
                {
                    foreach (string saved in new string[] { target, backup })
                    {
                        try { File.SetAccessControl(saved, PrivateFileSecurity()); }
                        catch (Exception) { permissionsWarning = true; }
                    }
                }
                return backup;
            }
            finally
            {
                if (ownTemp) { try { File.Delete(temp); } catch (Exception) { } }
            }
        }
    }
}
