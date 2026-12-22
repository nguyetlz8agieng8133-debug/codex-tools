using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("Codex 安装与导入助手")]
[assembly: AssemblyDescription("通过 Microsoft Store 安装桌面应用，本地导入个人登录文件并导出脱敏状态。非官方工具。")]
[assembly: AssemblyProduct("Codex 安装与导入助手")]
[assembly: AssemblyVersion("2.0.0.0")]

namespace LocalCodexImport
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string home = LoginFile.Home(Environment.GetEnvironmentVariable("CODEX_HOME"),
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
                using (var window = new ImportWindow(home)) Application.Run(window);
            }
            catch (ImportProblem e) { MessageBox.Show(e.Message, "Codex 安装与导入助手", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            catch (Exception) { MessageBox.Show("无法打开工具，请检查 Windows 用户目录和 CODEX_HOME 设置。", "Codex 安装与导入助手"); }
        }
    }

    internal static class Design
    {
        internal static Color Ink = Color.FromArgb(24, 36, 54);
        internal static Color Sub = Color.FromArgb(79, 96, 118);
        internal static Color Blue = Color.FromArgb(36, 79, 199);
        internal static Color Teal = Color.FromArgb(10, 113, 86);
        internal static Color Pale = Color.FromArgb(246, 249, 254);
        internal static Color Good = Color.FromArgb(242, 250, 246);
        internal static Color Line = Color.FromArgb(221, 228, 238);

        internal static GraphicsPath Rounded(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = 2 * radius;
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right-d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right-d, r.Bottom-d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom-d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        internal static void Sign(Graphics g, float x, float y, float size, bool success)
        {
            GraphicsState s = g.Save();
            g.TranslateTransform(x, y);
            g.ScaleTransform(size / 48f, size / 48f);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Rounded(new RectangleF(.3f, .3f, 47.4f, 47.4f), 13))
            using (var b = new SolidBrush(success ? Teal : Blue)) g.FillPath(b, p);
            using (var pen = new Pen(Color.White, 3.4f) { LineJoin=LineJoin.Round, StartCap=LineCap.Round, EndCap=LineCap.Round })
            {
                if (success) g.DrawLines(pen, new Point[] { new Point(13,24), new Point(21,32), new Point(36,16) });
                else
                {
                    g.DrawLine(pen,24,11,24,27);
                    g.DrawLines(pen,new Point[]{new Point(17,21),new Point(24,28),new Point(31,21)});
                    g.DrawLines(pen,new Point[]{new Point(12,29),new Point(12,35),new Point(36,35),new Point(36,29)});
                }
            }
            g.Restore(s);
        }
    }

    internal sealed class ActionButton : Button
    {
        private bool primary, hover, held;
        private readonly float scale;
        internal ActionButton(bool emphasis, float factor)
        {
            primary = emphasis; scale = factor; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand; UseVisualStyleBackColor = false; DoubleBuffered = true;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = held = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { held = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { held = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color face = primary ? (!Enabled ? Color.FromArgb(225,231,241) :
                (held ? Color.FromArgb(25,56,146) : (hover ? Color.FromArgb(29,64,169) : Design.Blue))) :
                (hover ? Color.FromArgb(233,239,252) : Color.White);
            Color ink = !Enabled ? Color.FromArgb(94,110,134) : (primary ? Color.White : Design.Blue);
            using (var shape = Design.Rounded(new RectangleF(1,1,Width-2,Height-2), 8*scale))
            using (var fill = new SolidBrush(face))
            using (var outline = new Pen(primary ? face : Color.FromArgb(175,193,228), scale))
            {
                g.FillPath(fill, shape);
                g.DrawPath(outline, shape);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle,-5,-5), ink, face);
        }
    }

    internal sealed class FilePanel : Panel
    {
        internal float Factor = 1;
        internal bool Ready, Completed, Over;
        internal FilePanel() { DoubleBuffered = true; }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color tint = Completed ? Design.Teal : Design.Blue;
            using (var p = Design.Rounded(new RectangleF(1,1,Width-2,Height-2), 13*Factor))
            using (var pen = new Pen(Over ? tint : (Completed ? Color.FromArgb(150,211,185) : Color.FromArgb(163,184,224)), (Over ? 2f : 1.2f) * Factor))
            {
                if (!Ready) pen.DashPattern = new float[] { 4, 4 };
                g.DrawPath(pen,p);
            }
            g.ScaleTransform(Factor, Factor);
            g.TranslateTransform(17, 28);
            using (var brush = new SolidBrush(Completed ? Color.FromArgb(216,242,231) : Color.FromArgb(224,234,255)))
                g.FillEllipse(brush,0,0,50,50);
            using (var pen = new Pen(tint, 2) { LineJoin=LineJoin.Round, StartCap=LineCap.Round, EndCap=LineCap.Round })
            {
                g.DrawPolygon(pen,new Point[]{new Point(15,12),new Point(28,12),new Point(35,19),new Point(35,38),new Point(15,38)});
                g.DrawLines(pen,new Point[]{new Point(28,13),new Point(28,19),new Point(34,19)});
                if (Ready)
                    g.DrawLines(pen,new Point[]{new Point(20,28),new Point(24,32),new Point(30,25)});
                else
                {
                    g.DrawLine(pen,20,25,29,25);
                    g.DrawLine(pen,20,30,26,30);
                }
            }
        }
    }

    internal sealed class ImportWindow : Form
    {
        private readonly string home;
        private readonly float scale;
        internal readonly FilePanel area;
        internal readonly Label title, subtitle, file, hint, status, location;
        internal readonly ActionButton choose, paste, apply, install, export;
        internal readonly Label setupText, legal, account, reportHint;
        private readonly LinkLabel store, detect, refresh;
        private readonly Timer elapsed;
        private readonly Stopwatch clock=new Stopwatch();
        private Desktop desktop;
        private bool installing, checking;
        private bool Busy { get { return installing || checking; } }
        private readonly ToolTip tips = new ToolTip();
        private byte[] pending;
        private bool done;
        private int U(float n) { return (int)Math.Round(n*scale); }
        private Rectangle Box(int x,int y,int w,int h) { return new Rectangle(U(x),U(y),U(w),U(h)); }
        private Font Face(float px,bool bold) { return new Font("Microsoft YaHei UI",px*scale,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel); }
        private Label Caption(Control parent, string text, int x,int y,int w,int h,float size,bool bold,Color fg)
        {
            var c = new Label { Bounds=Box(x,y,w,h), Text=text, AutoSize=false, AutoEllipsis=true, UseMnemonic=false,
                BackColor=Color.Transparent, ForeColor=fg, Font=Face(size,bold), TextAlign=ContentAlignment.MiddleLeft };
            parent.Controls.Add(c);
            return c;
        }
        private ActionButton ButtonAt(Control parent,string text,int x,int y,int w,int h,bool primary)
        {
            var c = new ActionButton(primary,scale) { Bounds=Box(x,y,w,h), Text=text, Font=Face(primary?16:14,true) };
            parent.Controls.Add(c);
            return c;
        }
        private LinkLabel Link(string caption,int x,int y,int w,EventHandler handler)
        {
            var l = new LinkLabel { Text=caption, Font=Face(14,false), Bounds=Box(x,y,w,28),
                TextAlign=ContentAlignment.MiddleLeft, LinkColor=Design.Blue, ActiveLinkColor=Design.Ink,
                VisitedLinkColor=Design.Blue, LinkBehavior=LinkBehavior.HoverUnderline, TabStop=true, UseMnemonic=false };
            l.LinkClicked+=delegate { handler(l,EventArgs.Empty); };
            Controls.Add(l);
            return l;
        }
        internal ImportWindow(string targetHome) : this(targetHome,0) {}
        internal ImportWindow(string targetHome, float testScale)
        {
            home=targetHome;
            AutoScaleMode=AutoScaleMode.None;
            using(Graphics g=CreateGraphics()) scale=testScale>0?testScale:Math.Min(g.DpiX/96f,
                Math.Min((Screen.FromControl(this).WorkingArea.Height-56)/615f,(Screen.FromControl(this).WorkingArea.Width-32)/638f));
            Text="Codex 安装与导入助手";
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize=new Size(U(638),U(615));
            StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false; DoubleBuffered=true; BackColor=Color.White;
            title=Caption(this,"Codex 安装与导入",90,16,410,35,23,true,Design.Ink);
            subtitle=Caption(this,"仅在你信任的个人电脑上使用。",91,52,466,23,14,false,Design.Sub);
            Caption(this,"v2.0",561,27,58,28,14,true,Design.Sub);
            Caption(this,"1    安装桌面版",28,99,215,32,17,true,Design.Ink);
            setupText=Caption(this,"正在检测应用…",28,131,403,29,14,false,Design.Sub);
            legal=Caption(this,"",28,163,397,24,13,false,Design.Sub);
            install=ButtonAt(this,"一键安装",444,103,166,45,true);
            install.Click+=delegate { StartInstall(); };
            store=Link("微软商店 ↗",439,160,92,delegate { OpenStore(); });
            detect=Link("重新检测",538,160,76,delegate { if(!Busy) Present(Desktop.Detect(),null); });
            tips.SetToolTip(store,Desktop.StoreUrl);
            tips.SetToolTip(install,"从 Microsoft Store 安装 OpenAI 发布的 ChatGPT 桌面版，内含 Codex。");
            elapsed=new Timer { Interval=1000 };
            elapsed.Tick+=delegate { if(installing) SetElapsed(); };
            Caption(this,"2    导入登录文件",28,211,280,31,17,true,Design.Ink);
            var privacy=Caption(this,"仅在本机处理",431,211,176,31,13,false,Design.Sub);
            privacy.TextAlign=ContentAlignment.MiddleRight;
            area=new FilePanel { Bounds=Box(28,251,582,106),Factor=scale,BackColor=Design.Pale };
            Controls.Add(area);
            file=Caption(area,"拖入官方 auth.json",78,22,244,31,16,true,Design.Ink);
            hint=Caption(area,"也可复制文件或完整 JSON 文本",78,54,248,28,13,false,Design.Sub);
            choose=ButtonAt(area,"选择文件",328,33,100,41,false);
            paste=ButtonAt(area,"粘贴  Ctrl+V",436,33,129,41,false);
            choose.Click+=delegate { Pick(); };
            paste.Click+=delegate { Paste(); };
            tips.SetToolTip(paste,"只在你点击粘贴或按 Ctrl+V 时读取复制的单个文件或 JSON 文本。");
            foreach(Control c in new Control[]{area,file,hint})
            {
                c.Cursor=Cursors.Hand;
                c.Click+=delegate { if(!done && !Busy) Pick(); };
            }
            Caption(this,"保存位置",28,366,79,28,14,true,Design.Ink);
            location=Caption(this,LoginFile.Destination(home),109,366,501,28,14,false,Design.Sub);
            tips.SetToolTip(location,LoginFile.Destination(home));
            status=Caption(this,"仅支持单个账号的官方格式。导入前请完全关闭 Codex。",28,395,586,42,14,false,Design.Sub);
            apply=ButtonAt(this,"确认导入",28,445,582,47,true);
            apply.Enabled=false;
            apply.Click+=delegate
            {
                if(done) { if(desktop.Installed) LaunchApp(); else Close(); }
                else Commit();
            };
            Caption(this,"本机账号状态",28,517,181,32,17,true,Design.Ink);
            account=Caption(this,"",28,551,417,26,14,false,Design.Sub);
            reportHint=Caption(this,"报告仅含脱敏信息，不能用于登录。",28,577,575,25,13,false,Design.Sub);
            refresh=Link("刷新",391,520,52,delegate { CheckAccount(false); });
            export=ButtonAt(this,"导出状态",455,517,155,43,false);
            export.Click+=delegate { CheckAccount(true); };
            tips.SetToolTip(export,"重新查询并保存 JSON 报告，包含本机登录方式、打码邮箱和套餐（如可用）。");
            tips.SetToolTip(refresh,"调用本机 Codex 查询账号，不验证在线会话。");
            SetupDrop();
            Present(testScale>0 ? Desktop.Missing : Desktop.Detect(),null);
            ResetReport();
            FormClosing+=delegate(object sender,FormClosingEventArgs e)
            {
                if(installing && e.CloseReason==CloseReason.UserClosing &&
                    MessageBox.Show(this,"关闭助手不会取消已开始的微软商店安装。仍要关闭吗？","安装进行中",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                    e.Cancel=true;
            };
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if(keyData==(Keys.Control|Keys.V)) { Paste(); return true; }
            if(keyData==Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Design.Sign(e.Graphics,U(28),U(23),U(47),done);
            using(var p=new Pen(Design.Line,scale))
                foreach(int y in new[]{88,199,506}) e.Graphics.DrawLine(p,U(28),U(y),U(610),U(y));
        }
        private void ClearPending()
        {
            if(pending!=null) Array.Clear(pending,0,pending.Length);
            pending=null;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) { ClearPending(); if(elapsed!=null) elapsed.Dispose(); tips.Dispose(); }
            base.Dispose(disposing);
        }
        private void UpdateButtons()
        {
            install.Enabled=!Busy && !desktop.Installed;
            detect.Enabled=store.Enabled=refresh.Enabled=export.Enabled=!Busy;
            choose.Enabled=paste.Enabled=!Busy && !done;
            apply.Enabled=!Busy && (done || pending!=null);
            AcceptButton=apply.Enabled ? apply : choose;
        }
        internal void Present(Desktop app,string note)
        {
            desktop=app;
            setupText.ForeColor=app.Installed ? Design.Teal : (note==null?Design.Sub:Color.FromArgb(163,65,29));
            setupText.Text=app.Installed ? "已安装  ·  ChatGPT 桌面版  "+app.VersionText :
                (note ?? "从微软商店下载安装含 Codex 的 ChatGPT 桌面版。");
            tips.SetToolTip(setupText,setupText.Text);
            legal.Text=app.Installed ? (done?"启动后，请在个人菜单中确认账号。":"可以直接导入。请在导入完成后再打开应用。") :
                "点击安装即同意微软商店源及应用许可条款。";
            install.Text=app.Installed ? "已安装" : (note==null?"一键安装":"重试安装");
            if(done) apply.Text=app.Installed?"打开 Codex":"完成";
            UpdateButtons();
        }
        private void SetElapsed()
        {
            install.Text="安装中  "+clock.Elapsed.ToString(@"mm\:ss");
        }
        internal void BeginInstall()
        {
            installing=true; clock.Restart(); SetElapsed(); elapsed.Start();
            setupText.ForeColor=Design.Blue;
            setupText.Text="正在通过 WinGet 从微软商店下载并安装…";
            legal.Text="请保持网络连接，完成后即可选择文件或粘贴。";
            UpdateButtons();
        }
        internal void FinishInstall(InstallResult result)
        {
            elapsed.Stop(); clock.Stop(); installing=false;
            Present(result.App,result.Note);
            if(result.App.Installed && !done)
            {
                setupText.Text="安装完成  ·  ChatGPT 桌面版  "+result.App.VersionText;
                if(pending==null) choose.Focus(); else apply.Focus();
            }
        }
        private async void StartInstall()
        {
            if(Busy || desktop.Installed) return;
            BeginInstall();
            InstallResult result;
            try { result=await Task.Run(()=>Desktop.Install()); }
            catch(Exception) { result=new InstallResult(Desktop.Missing,"安装未完成，请打开微软商店继续。",false); }
            if(IsDisposed || Disposing) return;
            FinishInstall(result);
            if(!result.App.Installed && result.Fallback) OpenStore();
        }
        private void OpenStore()
        {
            try { Desktop.OpenStore(); }
            catch(Exception) { MessageBox.Show(this,"请在微软商店搜索产品编号 "+Desktop.StoreId+"，确认发布者为 OpenAI。","打开微软商店"); }
        }
        private void LaunchApp()
        {
            if(Busy) return;
            try { Desktop.Launch(); }
            catch(Exception) { MessageBox.Show(this,"请从 Windows 开始菜单中打开 ChatGPT 或 Codex。","启动桌面应用"); }
        }
        private void ResetReport()
        {
            account.ForeColor=Design.Sub;
            account.Text=File.Exists(LoginFile.Destination(home))?"已有登录文件，点击「刷新」查看账号。":"未检测到登录文件，可刷新本机状态。";
        }
        internal void ShowReport(AccountReport report)
        {
            account.Text=report.Summary;
            tips.SetToolTip(account,account.Text);
            account.ForeColor=report.State=="recognized_locally"?Design.Teal:Design.Sub;
            reportHint.Text=report.State=="unknown"?"未获取到完整信息，报告会标注未知。":"报告隐藏邮箱，不含登录凭据，未验证在线会话。";
        }
        private async void CheckAccount(bool save)
        {
            if(Busy) return;
            checking=true; UpdateButtons();
            account.ForeColor=Design.Sub; account.Text="正在查询本机 Codex…";
            reportHint.Text="只请求当前账号信息，不强制刷新令牌。";
            try
            {
                AccountReport report=await Task.Run(()=>AccountReport.Read(Desktop.Detect(),home));
                if(IsDisposed || Disposing) return;
                Present(report.App,null);
                ShowReport(report);
                if(save) SaveReport(report);
            }
            catch(Exception)
            {
                if(!IsDisposed) { ResetReport(); reportHint.Text="暂时无法查询本机状态，请检查应用安装情况。"; }
            }
            finally { checking=false; if(!IsDisposed && !Disposing) UpdateButtons(); }
        }
        private void SaveReport(AccountReport report)
        {
            using(var dialog=new SaveFileDialog { Title="导出脱敏状态报告（不可用于登录）",Filter="JSON 状态报告 (*.json)|*.json",
                DefaultExt="json",FileName="Codex-status-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".json",
                RestoreDirectory=true,AddExtension=true,OverwritePrompt=false })
            {
                while(dialog.ShowDialog(this)==DialogResult.OK)
                {
                    try
                    {
                        report.Save(dialog.FileName);
                        reportHint.Text="已保存脱敏报告  ·  "+Path.GetFileName(dialog.FileName);
                        tips.SetToolTip(reportHint,Path.GetFileName(dialog.FileName));
                        return;
                    }
                    catch(ImportProblem e) { MessageBox.Show(this,e.Message,"更换报告文件名"); }
                    catch(Exception) { MessageBox.Show(this,"无法保存，请更换目录或文件名。","保存报告"); }
                }
            }
        }
        private void SetupDrop()
        {
            DragEventHandler enter=delegate(object sender,DragEventArgs e)
            {
                bool ok=!Busy && !done && e.Data.GetDataPresent(DataFormats.FileDrop) && (e.AllowedEffect & DragDropEffects.Copy)!=0;
                e.Effect=ok ? DragDropEffects.Copy : DragDropEffects.None;
                area.Over=ok; area.Invalidate();
            };
            DragEventHandler drop=delegate(object sender,DragEventArgs e)
            {
                area.Over=false; area.Invalidate();
                if(Busy || done) return;
                try { Receive(e.Data.GetData(DataFormats.FileDrop) as string[],null); }
                catch(Exception) { Fail("无法读取拖放的文件，请用「选择文件」重试。"); }
            };
            foreach(Control receiver in new Control[]{this,area,file,hint,choose,paste})
            {
                receiver.AllowDrop=true;
                receiver.DragEnter+=enter;
                receiver.DragLeave+=delegate { area.Over=false; area.Invalidate(); };
                receiver.DragDrop+=drop;
            }
        }
        private void Pick()
        {
            if(done || Busy) return;
            using(var dlg=new OpenFileDialog { Title="选择官方 auth.json 文件",Filter="JSON 文件 (*.json)|*.json",
                CheckFileExists=true,Multiselect=false,RestoreDirectory=true,DereferenceLinks=false })
                if(dlg.ShowDialog(this)==DialogResult.OK) SelectFile(dlg.FileName);
        }
        private void Paste()
        {
            if(done || Busy) return;
            try
            {
                if(Clipboard.ContainsFileDropList())
                {
                    var list=Clipboard.GetFileDropList();
                    if(list.Count!=1) { Fail("请只复制一个 JSON 文件。"); return; }
                    Receive(new string[]{list[0]},null);
                }
                else if(Clipboard.ContainsText(TextDataFormat.UnicodeText))
                    Receive(null,Clipboard.GetText(TextDataFormat.UnicodeText));
                else Fail("请先复制一个 JSON 文件或完整的官方 JSON 文本。");
            }
            catch(Exception) { Fail("剪贴板暂时不可用，请重试或使用「选择文件」。"); }
        }
        internal void Receive(string[] files,string text)
        {
            if(done || Busy) return;
            if(files!=null)
            {
                if(files.Length!=1) { Fail("请每次只选择或复制一个 JSON 文件。"); return; }
                SelectFile(files[0]); return;
            }
            ClearPending();
            try { Ready(LoginFile.FromText(text),"已粘贴 JSON 文本",true); }
            catch(ImportProblem e) { Fail(e.Message); }
            catch(Exception) { Fail("无法读取粘贴内容，请复制完整的官方 JSON 文本。"); }
        }
        private void Fail(string message)
        {
            ClearPending();
            area.Ready=false; area.Invalidate(); choose.Text="选择文件";
            file.Text="请重新选择或粘贴"; hint.Text="仅支持单个账号的官方 auth.json";
            status.Text=message; status.ForeColor=Color.FromArgb(171,52,34);
            UpdateButtons(); choose.Focus();
        }
        private void Ready(byte[] bytes,string label,bool fromText)
        {
            pending=bytes;
            file.Text=label;
            hint.Text="格式已检查，等待确认导入";
            choose.Text="重新选择"; area.Ready=true; area.Invalidate();
            status.ForeColor=Design.Sub;
            status.Text=fromText?"请先退出 Codex。导入后请清理含凭据的剪贴板历史。":"请确认文件来自你本人的账号，并完全退出 Codex。";
            UpdateButtons(); apply.Focus();
        }
        internal void SelectFile(string path)
        {
            if(done || Busy) return;
            ClearPending();
            try { Ready(LoginFile.ReadSelected(path,home),Path.GetFileName(path),false); }
            catch(ImportProblem e) { Fail(e.Message); }
            catch(Exception) { Fail("无法读取此文件。请将原始 JSON 文件保存到本机后重试。"); }
        }
        internal void Commit()
        {
            if(pending==null || done || Busy) return;
            try
            {
                bool exists=LoginFile.IsExisting(home);
                if(exists && MessageBox.Show(this,"此位置已有 auth.json。继续会在同一目录保留一份原文件的 .bak 备份，再替换登录文件。\n\n备份也包含登录凭据，请妥善保管。是否继续？",
                    "确认替换登录文件",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                bool permissionsWarning;
                string backup=LoginFile.Install(pending,home,exists,out permissionsWarning);
                ClearPending(); done=true; area.Completed=true; area.BackColor=Design.Good;
                foreach(Control receiver in new Control[]{this,area,file,hint,choose,paste}) receiver.AllowDrop=false;
                area.Invalidate(); Invalidate();
                subtitle.Text="登录文件已保存，请在桌面版中确认实际登录状态。";
                file.Text="已保存 auth.json"; file.ForeColor=Design.Teal; file.Width=U(460);
                hint.Width=U(473); hint.Text="如应用仍提示登录，桌面版可能需要单独授权。";
                choose.Visible=paste.Visible=false;
                foreach(Control c in new Control[]{area,file,hint}) c.Cursor=Cursors.Default;
                status.ForeColor=Design.Sub;
                status.Text=backup==null ? "请妥善保管原始文件，清理含凭据的剪贴板历史。" :
                    "旧登录文件已备份在同一目录，请妥善保管。\n"+Path.GetFileName(backup);
                if(permissionsWarning)
                {
                    status.ForeColor=Color.FromArgb(159,66,16);
                    status.Text="导入和备份已完成，但未能收紧文件权限。请检查目录权限。\n"+Path.GetFileName(backup);
                }
                ResetReport(); reportHint.Text="导出只包含脱敏状态，不能用于登录。";
                tips.SetToolTip(account,""); tips.SetToolTip(reportHint,"");
                Present(desktop,null); apply.Focus();
            }
            catch(ImportProblem e) { Fail(e.Message); }
            catch(UnauthorizedAccessException) { Fail("没有写入权限。请确认使用本人 Windows 账户，且目标目录可写。"); }
            catch(Exception) { Fail("无法写入。请关闭 Codex，检查磁盘空间和目录权限后重试。"); }
        }
    }
}
