// Agent-bridge Host — one app for every PC the admin connects to (office PC and branch PCs).
//   AgentBridgeHost.exe              -> install (when org.cfg is next to it) or the employee window
//   AgentBridgeHost.exe --service    -> the SYSTEM service (started by Windows)
//   AgentBridgeHost.exe --uninstall  -> remove
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AgentBridge
{
    static class HostProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            string a = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (a == "--service") { ServiceBase.Run(new HostService()); return 0; }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string self = Application.ExecutablePath;
            string org = Path.Combine(Path.GetDirectoryName(self), "org.cfg");

            if (a == "--uninstall") return Elevated("--uninstall") ? Installer.Uninstall() : 0;
            if (a == "--install" || (File.Exists(org) && !string.Equals(self, Paths.HostExe, StringComparison.OrdinalIgnoreCase)))
            {
                if (!Elevated("--install")) return 0;
                if (!File.Exists(org))
                {
                    MessageBox.Show("ملف الإعداد غير موجود، يُرجى استخدام حزمة التثبيت المرسلة من قسم تقنية المعلومات\r\n\r\nSetup file not found, please use the install package provided by IT", "Agent-bridge");
                    return 1;
                }
                Application.Run(new InstallForm(org));
                return 0;
            }

            bool fresh;
            using (var m = new Mutex(true, @"Local\AgentBridgeHostUI", out fresh))
            {
                if (!fresh) { PipeClient.Call("SHOW"); return 0; }
                Application.Run(new HostForm());
            }
            return 0;
        }

        // Returns true if already admin; otherwise relaunches elevated and returns false.
        static bool Elevated(string arg)
        {
            if (new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator)) return true;
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, arg) { Verb = "runas", UseShellExecute = true });
            }
            catch { }
            return false;
        }
    }

    // ---------------------------------------------------------------- texts
    static class HostText
    {
        public static Tr Make(string lang)
        {
            var t = new Tr(lang);
            t.Add("install", "التثبيت", "Setup");
            t.Add("q", "اختر طريقة وصول قسم تقنية المعلومات إلى هذا الجهاز", "Choose how IT can access this computer");
            t.Add("mCode", "بموافقتي ورمز تحقق (موصى به)", "Approval with a verification code (recommended)");
            t.Add("mCodeD", "يشارك المسؤول معك رمز تحقق تُدخله عند بدء كل جلسة", "IT provides a one-time code that you enter at the start of each session");
            t.Add("mOpen", "وصول دائم", "Unattended access");
            t.Add("mOpenD", "يتمكن المسؤول من الاتصال في أي وقت دون طلب موافقة، ويناسب الأجهزة المشتركة", "IT can connect at any time without approval, intended for shared or unattended computers");
            t.Add("priv", "يتطلب البرنامج صلاحيات النظام الكاملة ليتمكن المسؤول من عرض جميع النوافذ، بما فيها نوافذ أمان Windows", "Full system privileges are required so IT can view all windows, including Windows security prompts");
            t.Add("consent", "أوافق على وصول قسم تقنية المعلومات في {0} إلى هذا الجهاز بالطريقة المختارة، مع حقي في إنهاء أي جلسة في أي وقت", "I authorize the IT department of {0} to access this computer using the selected method, and I understand that I can end any session at any time");
            t.Add("go", "تثبيت", "Install");
            t.Add("working", "جارٍ التثبيت، يُرجى عدم إغلاق النافذة", "Installing, please keep this window open");
            t.Add("stepOf", "الخطوة {0} من 7 · {1}", "Step {0} of 7 · {1}");
            t.Add("elapsed", "المدة المنقضية {0}", "Elapsed {0}");
            t.Add("starting", "جارٍ البدء", "Starting");
            t.Add("s1", "تجهيز ملفات البرنامج", "Preparing application files");
            t.Add("s2", "تثبيت الشبكة الآمنة", "Installing the secure network");
            t.Add("s3", "تثبيت مكوّن سطح المكتب البعيد", "Installing the remote desktop component");
            t.Add("s4", "ضبط إعدادات الأمان", "Applying security settings");
            t.Add("s5", "إعداد جدار الحماية", "Configuring the firewall");
            t.Add("s6", "تسجيل خدمة البرنامج", "Registering the service");
            t.Add("s7", "تفعيل التشغيل مع Windows", "Enabling startup with Windows");
            t.Add("done", "اكتمل التثبيت، ويعمل البرنامج تلقائياً مع بدء تشغيل Windows", "Installation complete, the application now starts with Windows");
            t.Add("fail", "تعذّر إكمال التثبيت، يُرجى إرسال صورة من هذه النافذة إلى قسم تقنية المعلومات", "Installation could not be completed, please send a screenshot of this window to IT");
            t.Add("close", "إغلاق", "Close");
            t.Add("doneShort", "اكتمل التثبيت", "Installation complete");
            t.Add("failShort", "تعذّر إكمال التثبيت", "Installation not completed");
            t.Add("ready", "جاهز", "Ready");
            t.Add("down", "الخدمة متوقفة", "Service stopped");
            t.Add("notInst", "البرنامج غير مثبت على هذا الجهاز", "Not installed on this computer");
            t.Add("notInstD", "يُرجى التثبيت باستخدام الحزمة المرسلة من قسم تقنية المعلومات", "Please install using the package provided by IT");
            t.Add("downD", "يُرجى إعادة تشغيل الجهاز، وفي حال استمرار المشكلة يُرجى التواصل مع قسم تقنية المعلومات", "Please restart the computer, and contact IT if the issue persists");
            t.Add("live", "قسم تقنية المعلومات متصل بالجهاز الآن", "IT is connected to this computer");
            t.Add("end", "إنهاء الجلسة", "End session");
            t.Add("modeOpen", "طريقة الوصول: وصول دائم", "Access method: unattended access");
            t.Add("modeCode", "طريقة الوصول: بموافقتك ورمز تحقق", "Access method: approval with a verification code");
            t.Add("typeCode", "أدخل رمز التحقق الذي شاركه المسؤول معك", "Enter the verification code provided by IT");
            t.Add("allow", "السماح بالوصول", "Allow access");
            t.Add("warn", "لا تُدخل الرمز إلا أثناء تواصل المسؤول معك مباشرة", "Only enter the code while you are in direct contact with IT");
            t.Add("openFor", "الوصول متاح للمسؤول لمدة {0} ثانية", "Access is open to IT for {0} seconds");
            t.Add("bad", "رمز غير صحيح، المحاولات المتبقية: {0}", "Incorrect code, attempts remaining: {0}");
            t.Add("locked", "تم إيقاف الإدخال لمدة 5 دقائق بعد 3 محاولات غير صحيحة", "Input locked for 5 minutes after 3 incorrect attempts");
            t.Add("c1", "يمكنك إنهاء أي جلسة في أي وقت", "You can end any session at any time");
            t.Add("c2", "يمكنك تقييد طريقة الوصول، ويتطلب تفعيل الوصول الدائم رمز المسؤول", "You can restrict access at any time, unattended access can only be enabled with an IT code");
            t.Add("c3", "تُسجَّل جميع الجلسات في سجل الجلسات", "Every session is recorded in the session log");
            t.Add("log", "سجل الجلسات", "Session log");
            t.Add("change", "تغيير طريقة الوصول", "Change access method");
            t.Add("toCode", "هل تريد تغيير طريقة الوصول إلى الموافقة ورمز التحقق؟", "Change the access method to approval with a verification code?");
            t.Add("toOpen", "لتفعيل الوصول الدائم، أدخل رمز المسؤول", "Enter the IT code to enable unattended access");
            t.Add("hidden", "يستمر Agent-bridge في العمل في الخلفية", "Agent-bridge keeps running in the background");
            t.Add("open", "فتح", "Open");
            t.Add("checkUpd", "البحث عن تحديثات", "Check for updates");
            t.Add("verLbl", "الإصدار {0}", "Version {0}");
            t.Add("u_checking", "جارٍ البحث عن تحديثات", "Checking for updates");
            t.Add("u_latest", "الإصدار المثبت هو الأحدث", "This is the latest version");
            t.Add("u_unreachable", "تعذّر الوصول إلى خادم التحديث، وستُعاد المحاولة تلقائياً", "The update server is not reachable, another attempt will be made automatically");
            t.Add("u_updating", "جارٍ تثبيت التحديث، وستُفتح النافذة مجدداً تلقائياً", "Installing the update, the window will reopen automatically");
            t.Add("u_waiting", "سيُثبَّت التحديث بعد انتهاء الجلسة الحالية", "The update will install after the current session ends");
            t.Add("u_rejected", "تم رفض التحديث لعدم تطابق التوقيع", "The update was rejected because its signature does not match");
            t.Add("ok", "موافق", "OK");
            t.Add("cancel", "إلغاء", "Cancel");
            return t;
        }
    }

    // ---------------------------------------------------------------- install window
    class InstallForm : Form
    {
        readonly Dictionary<string, string> org;
        readonly string orgPath;
        Tr t;
        string mode = "code";
        TextBox logBox;
        Progress bar;
        int step;
        string stepName = "";
        DateTime started, stepStarted;
        System.Windows.Forms.Timer clock;

        public InstallForm(string orgPath)
        {
            this.orgPath = orgPath;
            org = Cfg.Load(orgPath);
            t = HostText.Make("en"); // English first; the employee can switch to Arabic
            if (Cfg.Get(org, "defaultMode", "") == "open") mode = "open";
            Build();
        }

        void Build()
        {
            Controls.Clear();
            Theme.Form(this, t.Rtl, "Agent-bridge · " + t["install"], 480, 600);
            var col = Theme.Column(20);
            Controls.Add(col);
            int w = 400; // leaves room for the scroll bar so nothing is cut off

            var langs = Theme.Row();
            var ar = Theme.Btn("العربية", t.Lang == "ar");
            var en = Theme.Btn("English", t.Lang == "en");
            ar.Click += delegate { t = HostText.Make("ar"); Build(); };
            en.Click += delegate { t = HostText.Make("en"); Build(); };
            langs.Controls.Add(ar); langs.Controls.Add(en);
            col.Controls.Add(langs);

            col.Controls.Add(Theme.Wrap(t["q"], w, 14, Theme.Text));
            var rCode = Radio(t["mCode"], t["mCodeD"], mode == "code", w);
            var rOpen = Radio(t["mOpen"], t["mOpenD"], mode == "open", w);
            rCode.CheckedChanged += delegate { if (rCode.Checked) mode = "code"; };
            rOpen.CheckedChanged += delegate { if (rOpen.Checked) mode = "open"; };
            col.Controls.Add(rCode);
            col.Controls.Add(rOpen);

            var note = Theme.Wrap(t["priv"], w, 9.5f, Theme.Muted);
            col.Controls.Add(note);

            var consent = new CheckBox { Text = string.Format(t["consent"], Cfg.Get(org, "company", "")), AutoSize = false, Size = new Size(w, 62), TextAlign = ContentAlignment.TopLeft, CheckAlign = ContentAlignment.TopLeft, ForeColor = Theme.Text, Font = Theme.F(9.5f, false), Margin = new Padding(0, 8, 0, 8) };
            col.Controls.Add(consent);

            var go = Theme.Btn(t["go"], true);
            go.Enabled = false;
            consent.CheckedChanged += delegate { go.Enabled = consent.Checked; };
            col.Controls.Add(go);

            logBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = w, Height = 150, BackColor = Theme.Bar, ForeColor = Theme.Muted, BorderStyle = BorderStyle.FixedSingle, RightToLeft = RightToLeft.No, Font = Theme.Px("Consolas", 8.5f), Visible = false };
            bar = new Progress(t.Rtl) { Size = new Size(w, 58), Margin = new Padding(0, 6, 0, 6), Visible = false };
            col.Controls.Add(bar);
            col.Controls.Add(logBox);

            go.Click += delegate
            {
                // the choices are settled: fold them into one line so the progress and log stay in view
                foreach (Control c in new Control[] { langs, rCode, rOpen, note, consent }) c.Visible = false;
                var chosen = Theme.Wrap((mode == "open" ? t["modeOpen"] : t["modeCode"]), w, 10, Theme.Muted);
                col.Controls.Add(chosen); col.Controls.SetChildIndex(chosen, col.Controls.GetChildIndex(go));
                logBox.Height = 190;
                started = stepStarted = DateTime.Now; step = 0; stepName = t["starting"];
                bar.Visible = true;
                clock = new System.Windows.Forms.Timer { Interval = 500 };
                clock.Tick += delegate { Tick(); };
                clock.Start(); Tick();
                go.Enabled = false; consent.Enabled = false; rCode.Enabled = false; rOpen.Enabled = false; ar.Enabled = false; en.Enabled = false;
                go.Text = t["working"];
                logBox.Visible = true;
                var th = new Thread(() =>
                {
                    bool ok = false;
                    try { ok = Installer.Install(org, orgPath, mode, t.Lang, Log); }
                    catch (Exception ex) { Log("ERROR: " + ex.Message); }
                    BeginInvoke((Action)delegate
                    {
                        clock.Stop();
                        bar.Running = false; bar.Failed = !ok;
                        if (ok) bar.Percent = 100;
                        bar.Line1 = ok ? t["doneShort"] : t["failShort"];
                        bar.Invalidate();
                        go.Visible = false;
                        var msg = Theme.Wrap(ok ? t["done"] : t["fail"], w, 10, ok ? Theme.Ok : Theme.Danger);
                        col.Controls.Add(msg); col.Controls.SetChildIndex(msg, col.Controls.GetChildIndex(bar) + 1);
                        go.BackColor = ok ? Theme.Ok : Theme.Danger;
                        var close = Theme.Btn(t["close"], false);
                        close.Click += delegate { Close(); };
                        col.Controls.Add(close);
                        Theme.Fit(this);
                    });
                });
                th.IsBackground = true;
                th.Start();
                logBox.Visible = true;
                Theme.Fit(this);
            };
            if (IsHandleCreated) Theme.Fit(this); // rebuilt for another language
        }

        RadioButton Radio(string title, string desc, bool on, int w)
        {
            return new RadioButton { Text = title + "\r\n" + desc, Checked = on, AutoSize = false, Size = new Size(w, 78), TextAlign = ContentAlignment.TopLeft, CheckAlign = ContentAlignment.TopLeft, ForeColor = Theme.Text, Font = Theme.F(10.5f, false), Margin = new Padding(0, 6, 0, 6) };
        }

        void Log(string s)
        {
            if (IsDisposed) return;
            BeginInvoke((Action)delegate
            {
                logBox.AppendText(s + "\r\n");
                // step lines look like "3/7 RustDesk…"
                var m = System.Text.RegularExpressions.Regex.Match(s, @"^(\d)/7 (.+?)…?$");
                if (m.Success) { step = int.Parse(m.Groups[1].Value); stepName = t["s" + step]; stepStarted = DateTime.Now; Tick(); }
            });
        }

        // The bar keeps moving inside a long step (it eases toward the next step, never past it),
        // and the clock shows the install is still alive.
        void Tick()
        {
            double inStep = 1 - Math.Exp(-(DateTime.Now - stepStarted).TotalSeconds / 45.0);
            double pct = step == 0 ? 2 : ((step - 1) + 0.92 * inStep) / 7.0 * 100;
            bar.Percent = Math.Max(bar.Percent, Math.Min(99, pct));
            var el = DateTime.Now - started;
            bar.Line1 = step == 0 ? stepName : string.Format(t["stepOf"], step, stepName);
            bar.Line2 = string.Format(t["elapsed"], ((int)el.TotalMinutes) + ":" + el.Seconds.ToString("00"));
            bar.Invalidate();
        }
    }

    // Install progress: a label, a moving bar with the percent, and how long it has been running.
    class Progress : Control
    {
        public double Percent;
        public string Line1 = "", Line2 = "";
        public bool Running = true, Failed;
        readonly bool rtl;
        int phase;
        readonly System.Windows.Forms.Timer anim;

        public Progress(bool rtl)
        {
            this.rtl = rtl;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            anim = new System.Windows.Forms.Timer { Interval = 40 };
            anim.Tick += delegate { if (Running && Visible) { phase = (phase + 6) % 2000; Invalidate(); } };
            anim.Start();
        }

        protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var al = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            string pct = Failed ? "" : ((int)Percent) + "%";
            var pctSize = TextRenderer.MeasureText(pct, Theme.F(10, true));
            var top = new Rectangle(0, 0, Width - pctSize.Width - 8, 24);
            TextRenderer.DrawText(g, Line1, Theme.F(9.5f, true), top, Failed ? Theme.Danger : Theme.Text, al | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, pct, Theme.F(10, true), new Rectangle(rtl ? 0 : Width - pctSize.Width, 0, pctSize.Width, 24), Failed ? Theme.Danger : Theme.Accent, TextFormatFlags.VerticalCenter);
            var track = new Rectangle(0, 28, Width - 1, 8);
            using (var path = Theme.Round(track, 3)) using (var b = new SolidBrush(Theme.Line)) g.FillPath(b, path);
            int fw = (int)(track.Width * Math.Max(0, Math.Min(100, Percent)) / 100.0);
            if (fw > 6)
            {
                var fill = new Rectangle(rtl ? track.Right - fw : track.X, track.Y, fw, track.Height);
                using (var path = Theme.Round(fill, 3))
                {
                    var c1 = Failed ? Theme.Danger : Theme.Accent; var c2 = Failed ? Theme.Danger : Theme.Accent2;
                    using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(fill.X, fill.Y, fill.Width + 1, fill.Height), c1, c2, 0f)) g.FillPath(b, path);
                    if (Running)
                    {
                        // a light sweep that runs across the filled part while work is going on
                        g.SetClip(path);
                        int x = fill.X + (phase % (fill.Width + 80)) - 80;
                        if (rtl) x = fill.Right - (phase % (fill.Width + 80));
                        using (var sw = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(x, fill.Y, 80, fill.Height), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(110, 255, 255, 255), 0f))
                        {
                            sw.SetBlendTriangularShape(0.5f);
                            g.FillRectangle(sw, x, fill.Y, 80, fill.Height);
                        }
                        g.ResetClip();
                    }
                }
            }
            TextRenderer.DrawText(g, Line2, Theme.F(8.5f, false), new Rectangle(0, 38, Width, 20), Theme.Muted, al | TextFormatFlags.VerticalCenter);
        }
    }

    // ---------------------------------------------------------------- install / uninstall steps
    static class Installer
    {
        const string ServiceName = "AgentBridgeHost";
        const string FwRule = "Agent-bridge RustDesk";

        public static bool Install(Dictionary<string, string> org, string orgPath, string mode, string lang, Action<string> log)
        {
            string authKey = Cfg.Get(org, "authkey", "");
            string secret = Cfg.Get(org, "secret", "");
            string adminIp = Cfg.Get(org, "adminip", "");
            if (authKey == "" || secret == "" || adminIp == "") { log("org.cfg is incomplete (authkey/secret/adminip)."); return false; }
            string host = Dns.GetHostName();

            log("1/7 Agent-bridge files…");
            AgentBridge.Run.Exec("sc.exe", "stop " + ServiceName, null, 20000);
            Thread.Sleep(1500);
            Directory.CreateDirectory(Paths.HostDir);
            if (!string.Equals(Application.ExecutablePath, Paths.HostExe, StringComparison.OrdinalIgnoreCase))
            {
                HostService.CloseWindows();
                // a running copy can be renamed but not overwritten
                if (File.Exists(Paths.HostExe)) try { File.Move(Paths.HostExe, Path.Combine(Paths.HostDir, "AgentBridgeHost.old" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".exe")); } catch { }
                File.Copy(Application.ExecutablePath, Paths.HostExe, true);
            }

            Directory.CreateDirectory(Paths.DataDir);
            LockDown(Paths.DataDir);
            var cfg = new Dictionary<string, string>();
            cfg["company"] = Cfg.Get(org, "company", "");
            cfg["admin"] = Cfg.Get(org, "admin", "IT");
            cfg["secret"] = secret;
            cfg["adminip"] = adminIp;
            cfg["mode"] = mode;
            cfg["lang"] = lang; cfg["langv2"] = "1";
            cfg["host"] = host;
            cfg["signpub"] = Cfg.Get(org, "signpub", "");
            Cfg.Save(Paths.HostCfg, cfg);

            log("2/7 Tailscale…");
            if (!File.Exists(Paths.Tailscale))
            {
                bool x64 = Environment.Is64BitOperatingSystem;
                if (Legacy)
                {
                    // Tailscale on Windows 7 needs Microsoft's KB2921916 hotfix first.
                    string kb = Fetch(x64 ? Installers.Hotfix7x64 : Installers.Hotfix7x86, log);
                    if (kb == null) return false;
                    int r = AgentBridge.Run.Exec("wusa.exe", "\"" + kb + "\" /quiet /norestart", null, 900000);
                    log(r == 2359302 ? "KB2921916 already installed." : "KB2921916 → " + r);
                    Done(kb);
                    if (r == 3010)
                    {
                        // The hotfix works only after a restart; Tailscale can't connect before it.
                        log("RESTART: يلزم إعادة تشغيل الجهاز ثم تشغيل AgentBridgeHost.exe مرة أخرى من المجلد نفسه / Restart the computer, then run AgentBridgeHost.exe again from the same folder");
                        return false;
                    }
                }
                else if (!x64) { log("This package needs 64-bit Windows 10 or 11."); return false; }
                string ts = Fetch(Legacy ? (x64 ? Installers.Tailscale7x64 : Installers.Tailscale7x86) : Installers.Tailscale, log);
                if (ts == null) return false;
                AgentBridge.Run.Exec("msiexec", "/i \"" + ts + "\" /qn /norestart", log, 900000);
                Done(ts);
                // Tailscale's tray app opens a sign-in page after installing; the key below signs in instead.
                foreach (var p in Process.GetProcessesByName("tailscale-ipn")) try { p.Kill(); } catch { }
                WaitFor(() => File.Exists(Paths.Tailscale), 60);
            }
            if (!File.Exists(Paths.Tailscale)) { log("Tailscale was not installed."); return false; }
            WaitFor(() => AgentBridge.Run.Exec(Paths.Tailscale, "version", null, 15000) == 0, 30);
            int up = AgentBridge.Run.Exec(Paths.Tailscale, "up --reset --unattended --authkey=" + authKey + " --hostname=" + Crypto.Norm(host), log, 120000);
            if (up != 0) { log("tailscale up failed."); return false; }
            // Windows 10/11 keep Tailscale current by themselves. Windows 7 stays on the last version that runs there.
            if (!Legacy) AgentBridge.Run.Exec(Paths.Tailscale, "set --auto-update=true", log, 60000);

            log("3/7 RustDesk…");
            if (!File.Exists(Paths.RustDesk))
            {
                if (!InstallRustDesk(log)) return false;
                WaitFor(() => File.Exists(Paths.RustDesk), 60);
            }
            if (!File.Exists(Paths.RustDesk)) { log("RustDesk was not installed."); return false; }
            if (!ServiceExists("RustDesk"))
            {
                AgentBridge.Run.Exec(Paths.RustDesk, "--install-service", log, 120000);
                WaitFor(() => ServiceExists("RustDesk"), 60);
            }
            if (!ServiceExists("RustDesk")) { log("RustDesk service missing."); return false; }

            log("4/7 RustDesk security…");
            ApplyOptions(adminIp, log);
            string pw = mode == "open" ? Crypto.OpenPassword(secret, host) : Crypto.RandomPassword();
            // the service keeps retrying if RustDesk isn't ready yet
            HostService.SetPassword(pw, 6, log);

            log("5/7 Firewall…");
            AgentBridge.Run.Exec("netsh", "advfirewall firewall delete rule name=\"" + FwRule + "\"", null, 20000);
            AgentBridge.Run.Exec("netsh", "advfirewall firewall add rule name=\"" + FwRule + "\" dir=in action=allow protocol=TCP localport=" + Paths.RustDeskPort + " remoteip=" + adminIp, log, 20000);

            log("6/7 Agent-bridge service…");
            AgentBridge.Run.Exec("sc.exe", "delete " + ServiceName, null, 20000);
            Thread.Sleep(1000);
            AgentBridge.Run.Exec("sc.exe", "create " + ServiceName + " binPath= \"\\\"" + Paths.HostExe + "\\\" --service\" start= auto DisplayName= \"Agent-bridge Host\"", log, 20000);
            AgentBridge.Run.Exec("sc.exe", "failure " + ServiceName + " reset= 86400 actions= restart/5000/restart/5000/restart/5000", null, 20000);
            AgentBridge.Run.Exec("sc.exe", "start " + ServiceName, null, 20000);
            if (!ServiceExists(ServiceName)) { log("Service was not created."); return false; }

            log("7/7 Start with Windows…");
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run"))
                k.SetValue("AgentBridge", "\"" + Paths.HostExe + "\"");

            try { File.Delete(orgPath); log("org.cfg removed from the package folder."); } catch { }
            try { Process.Start("explorer.exe", "\"" + Paths.HostExe + "\""); } catch { }
            log("OK — " + host);
            return true;
        }

        public static int Uninstall()
        {
            if (MessageBox.Show("هل تريد إزالة Agent-bridge من هذا الجهاز؟\r\n\r\nRemove Agent-bridge from this computer?", "Agent-bridge", MessageBoxButtons.YesNo) != DialogResult.Yes) return 0;
            AgentBridge.Run.Exec("sc.exe", "stop " + ServiceName, null, 20000);
            AgentBridge.Run.Exec("sc.exe", "delete " + ServiceName, null, 20000);
            AgentBridge.Run.Exec("netsh", "advfirewall firewall delete rule name=\"" + FwRule + "\"", null, 20000);
            if (File.Exists(Paths.RustDesk)) AgentBridge.Run.Exec(Paths.RustDesk, "--password " + Crypto.RandomPassword(), null, 60000);
            using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true))
                if (k != null) k.DeleteValue("AgentBridge", false);
            try { Directory.Delete(Paths.DataDir, true); } catch { }
            foreach (var p in Process.GetProcessesByName("AgentBridgeHost")) if (p.Id != Process.GetCurrentProcess().Id) try { p.Kill(); } catch { }
            MessageBox.Show("تمت إزالة Agent-bridge، ويبقى RustDesk وTailscale مثبتين ويمكن إزالتهما من إعدادات التطبيقات\r\n\r\nAgent-bridge has been removed, RustDesk and Tailscale remain installed and can be removed from Apps", "Agent-bridge");
            return 0;
        }

        // RustDesk settings for Agent-bridge: direct connections from the admin devices only, permanent password.
        public static void ApplyOptions(string whitelist, Action<string> log)
        {
            SetOpt("direct-server", "Y", log);
            SetOpt("whitelist", whitelist, log);
            SetOpt("verification-method", "use-permanent-password", log);
            SetOpt("approve-mode", "password", log);
            SetOpt("enable-lan-discovery", "N", log);
            SetOpt("allow-remote-config-modification", "N", log);
            SetOpt("allow-auto-update", Legacy ? "N" : "Y", log); // RustDesk updates itself from its official releases
        }

        static void SetOpt(string k, string v, Action<string> log)
        {
            string o = AgentBridge.Run.Out(Paths.RustDesk, "--option " + k + " " + v, 60000);
            if (o.Length > 0) log("  " + k + ": " + o); // RustDesk prints nothing when the option is set
        }

        public static bool ServiceExists(string name)
        {
            return ServiceController.GetServices().Any(s => string.Equals(s.ServiceName, name, StringComparison.OrdinalIgnoreCase));
        }

        // Windows 7 / 8: no CurrentMajorVersionNumber in the registry (it exists from Windows 10 on).
        public static bool Legacy
        {
            get
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                        return k == null || k.GetValue("CurrentMajorVersionNumber") == null;
                }
                catch { return false; }
            }
        }

        static string PackageDir { get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "installers"); } }

        // A verified installer: the copy inside the package, or else the official download. Null when neither checks out.
        static string Fetch(string name, Action<string> log)
        {
            string inPkg = Path.Combine(PackageDir, name);
            if (Installers.Ok(inPkg)) { log(name + " ✓"); return inPkg; }
            if (File.Exists(inPkg)) log(name + ": the copy in the package does not match, downloading the official file…");
            string dl = Path.Combine(Paths.DataDir, name);
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                log("Downloading " + name + "…");
                using (var wc = new WebClient()) wc.DownloadFile(Installers.Known[name][1], dl);
            }
            catch (Exception e) { log("Download failed: " + e.Message); Done(dl); return null; }
            if (!Installers.Ok(dl)) { log(name + " does not match the expected file. Stopped."); Done(dl); return null; }
            return dl;
        }

        // Remove a downloaded copy; files inside the package are left alone.
        static void Done(string file)
        {
            if (file != null && file.StartsWith(Paths.DataDir, StringComparison.OrdinalIgnoreCase)) try { File.Delete(file); } catch { }
        }

        static bool InstallRustDesk(Action<string> log)
        {
            string f = Fetch(Legacy ? Installers.RustDesk7 : Installers.RustDesk, log);
            if (f == null) return false;
            if (Legacy) AgentBridge.Run.Exec(f, "--silent-install", log, 900000);
            else AgentBridge.Run.Exec("msiexec", "/i \"" + f + "\" /qn /norestart", log, 900000);
            Done(f);
            return true;
        }

        static void WaitFor(Func<bool> cond, int seconds)
        {
            for (int i = 0; i < seconds; i++) { if (cond()) return; Thread.Sleep(1000); }
        }

        // Only SYSTEM and Administrators can read the folder that holds the secret.
        static void LockDown(string dir)
        {
            var sec = new DirectorySecurity();
            sec.SetAccessRuleProtection(true, false);
            var inh = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            sec.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), FileSystemRights.FullControl, inh, PropagationFlags.None, AccessControlType.Allow));
            sec.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), FileSystemRights.FullControl, inh, PropagationFlags.None, AccessControlType.Allow));
            Directory.SetAccessControl(dir, sec);
        }
    }

    // ---------------------------------------------------------------- SYSTEM service
    class HostService : ServiceBase
    {
        Dictionary<string, string> cfg;
        string host, secret;
        DateTime openUntil = DateTime.MinValue;
        DateTime lockedUntil = DateTime.MinValue;
        int fails;
        bool active;
        string activePeer = "";
        bool showRequested;
        System.Threading.Timer timer;
        Thread pipeThread;
        volatile bool stopping;
        readonly object gate = new object();

        public HostService() { ServiceName = "AgentBridgeHost"; CanStop = true; }

        protected override void OnStart(string[] args)
        {
            cfg = Cfg.Load(Paths.HostCfg);
            // English became the default language; earlier installs saved Arabic without a choice being made
            if (!cfg.ContainsKey("langv2")) { cfg["lang"] = "en"; cfg["langv2"] = "1"; try { Cfg.Save(Paths.HostCfg, cfg); } catch { } }
            secret = Cfg.Get(cfg, "secret", "");
            host = Cfg.Get(cfg, "host", Dns.GetHostName());
            ApplyMode(); // applied in the background, retried until RustDesk accepts it
            Log("Service started · mode=" + Mode + " · v" + AppVersion.V);
            Cleanup();
            if (File.Exists(RelaunchFlag)) { try { File.Delete(RelaunchFlag); } catch { } UserLaunch.StartWindow(Paths.HostExe); }
            timer = new System.Threading.Timer(Tick, null, 2000, 2000);
            pipeThread = new Thread(PipeLoop) { IsBackground = true };
            pipeThread.Start();
            new Thread(KeepAwake) { IsBackground = true }.Start();
        }

        protected override void OnStop()
        {
            stopping = true;
            if (timer != null) timer.Dispose();
            if (Mode == "code") SetPassword(Crypto.RandomPassword(), 1, null);
            Log("Service stopped");
            try { using (var c = new NamedPipeClientStream(".", Paths.Pipe)) c.Connect(300); } catch { }
        }

        string Mode { get { return Cfg.Get(cfg, "mode", "code"); } }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x1, ES_DISPLAY_REQUIRED = 0x2;

        // Always open: the PC does not go to sleep, so IT can reach it at any time. During a session the
        // screen stays on as well. The screen saver and the lock screen do not stop RustDesk. Released when
        // the mode changes or the service stops; closing a laptop lid or shutting down still wins.
        void KeepAwake()
        {
            uint last = uint.MaxValue;
            while (!stopping)
            {
                uint want = ES_CONTINUOUS;
                if (Mode == "open" || active) want |= ES_SYSTEM_REQUIRED;
                if (active) want |= ES_DISPLAY_REQUIRED;
                if (want != last)
                {
                    SetThreadExecutionState(want);
                    if ((want & ES_SYSTEM_REQUIRED) != (last & ES_SYSTEM_REQUIRED) || last == uint.MaxValue)
                        Log((want & ES_SYSTEM_REQUIRED) != 0 ? "Sleep is held off while access is open" : "Normal sleep settings apply");
                    last = want;
                }
                Thread.Sleep(5000);
            }
            SetThreadExecutionState(ES_CONTINUOUS);
        }

        void ApplyMode()
        {
            lock (gate) Want(Mode == "open" ? Crypto.OpenPassword(secret, host) : Crypto.RandomPassword());
            openUntil = DateTime.MinValue;
        }

        // RustDesk takes a new password only through its running service. A password that didn't go
        // through is kept here and retried every 20 seconds until RustDesk answers "Done".
        string pendingPw;
        DateTime nextPw = DateTime.MinValue, lastPwFail = DateTime.MinValue;
        volatile bool pwBusy;

        void Want(string pw) { pendingPw = pw; nextPw = DateTime.MinValue; }

        void RetryPassword()
        {
            if (pendingPw == null || pwBusy || DateTime.UtcNow < nextPw) return;
            string pw = pendingPw; pwBusy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok = SetPassword(pw, 1, null);
                lock (gate)
                {
                    if (ok && pendingPw == pw) { pendingPw = null; Log("RustDesk password applied"); }
                    else if (!ok)
                    {
                        nextPw = DateTime.UtcNow.AddSeconds(20);
                        if (DateTime.UtcNow - lastPwFail > TimeSpan.FromMinutes(10)) { lastPwFail = DateTime.UtcNow; Log("RustDesk is not accepting the password yet, retrying"); }
                    }
                    pwBusy = false;
                }
            });
        }

        public static bool SetPassword(string pw, int tries, Action<string> log)
        {
            if (!File.Exists(Paths.RustDesk)) return false;
            string last = "";
            for (int i = 0; i < tries; i++)
            {
                AgentBridge.Run.Exec("sc.exe", "start RustDesk", null, 20000);
                if (i > 0) Thread.Sleep(5000);
                last = AgentBridge.Run.Out(Paths.RustDesk, "--password " + pw, 60000);
                if (last.Contains("Done")) { if (log != null) log("  RustDesk password ✓"); return true; }
            }
            if (log != null) log("  RustDesk password not applied yet (" + last + "), the service will retry");
            return false;
        }

        void Tick(object _)
        {
            lock (gate)
            {
                try
                {
                    var conns = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections()
                        .Where(c => c.LocalEndPoint.Port == Paths.RustDeskPort && c.State == TcpState.Established).ToList();
                    bool now = conns.Count > 0;
                    if (now && !active) { activePeer = conns[0].RemoteEndPoint.Address.ToString(); Log("Session started from " + activePeer); if (Mode != "open") showRequested = true; }
                    if (!now && active) Log("Session ended");
                    active = now;
                    RetryPassword();
                    if (!checking && DateTime.UtcNow > nextCheck)
                    {
                        checking = true; nextCheck = DateTime.UtcNow.AddMinutes(2); // small request; also carries IT commands
                        ThreadPool.QueueUserWorkItem(delegate
                        {
                            try { CheckUpdate(); }
                            catch (Exception e) { Log("Update check failed: " + e.Message); }
                            finally { checking = false; }
                        });
                    }
                    if (openUntil != DateTime.MinValue && DateTime.UtcNow > openUntil)
                    {
                        openUntil = DateTime.MinValue;
                        if (Mode == "code") { Want(Crypto.RandomPassword()); Log("Code window closed"); }
                    }
                }
                catch { }
            }
        }

        void PipeLoop()
        {
            var sec = new PipeSecurity();
            sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
            sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            while (!stopping)
            {
                try
                {
                    using (var s = new NamedPipeServerStream(Paths.Pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None, 4096, 4096, sec))
                    {
                        s.WaitForConnection();
                        if (stopping) break;
                        var r = new StreamReader(s, Encoding.UTF8);
                        var w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true };
                        string line = r.ReadLine() ?? "";
                        string reply;
                        lock (gate) reply = Handle(line.Trim());
                        w.WriteLine(reply);
                        s.WaitForPipeDrain();
                    }
                }
                catch { Thread.Sleep(200); }
            }
        }

        string Handle(string line)
        {
            var p = line.Split(' ');
            string cmd = p[0].ToUpperInvariant();
            DateTime now = DateTime.UtcNow;
            switch (cmd)
            {
                case "STATUS":
                    int openSecs = openUntil > now ? (int)(openUntil - now).TotalSeconds : 0;
                    int lockSecs = lockedUntil > now ? (int)(lockedUntil - now).TotalSeconds : 0;
                    bool show = showRequested; showRequested = false;
                    return string.Join("|", Mode, Cfg.Get(cfg, "lang", "en"), active ? "1" : "0", openSecs.ToString(), lockSecs.ToString(),
                        (3 - fails).ToString(), show ? "1" : "0", Clean(Cfg.Get(cfg, "company", "")), Clean(Cfg.Get(cfg, "admin", "IT")), updState);
                case "SHOW":
                    showRequested = true; return "OK";
                case "UPDATE":
                    updState = "checking"; nextCheck = DateTime.MinValue; return "OK";
                case "CODE":
                    if (lockedUntil > now) return "LOCKED";
                    if (Mode != "code") return "OK";
                    if (p.Length > 1 && Crypto.VerifyCode(secret, host, p[1]))
                    {
                        fails = 0;
                        string cpw = Crypto.CodePassword(secret, host, p[1]);
                        if (!SetPassword(cpw, 1, null)) Want(cpw);
                        openUntil = now.AddSeconds(60);
                        Log("Employee approved with a valid code (open 60s)");
                        return "OK";
                    }
                    fails++;
                    Log("Wrong code attempt " + fails);
                    if (fails >= 3) { fails = 0; lockedUntil = now.AddMinutes(5); Log("Locked 5 minutes after 3 wrong codes"); return "LOCKED"; }
                    return "BAD " + (3 - fails);
                case "MODE":
                    if (p.Length > 1 && p[1] == "code")
                    {
                        cfg["mode"] = "code"; Cfg.Save(Paths.HostCfg, cfg); ApplyMode(); Log("Employee set access to: approval + code"); return "OK";
                    }
                    if (p.Length > 2 && p[1] == "open")
                    {
                        if (lockedUntil > now) return "LOCKED";
                        if (!Crypto.VerifyCode(secret, host, p[2]))
                        {
                            fails++; Log("Wrong code attempt " + fails);
                            if (fails >= 3) { fails = 0; lockedUntil = now.AddMinutes(5); return "LOCKED"; }
                            return "BAD " + (3 - fails);
                        }
                        fails = 0; cfg["mode"] = "open"; Cfg.Save(Paths.HostCfg, cfg); ApplyMode(); Log("Access set to always open with the admin code"); return "OK";
                    }
                    return "ERR";
                case "LANG":
                    if (p.Length > 1) { cfg["lang"] = p[1] == "en" ? "en" : "ar"; Cfg.Save(Paths.HostCfg, cfg); }
                    return "OK";
                case "END":
                    Log("Employee ended the session");
                    if (Mode == "code") Want(Crypto.RandomPassword());
                    openUntil = DateTime.MinValue;
                    AgentBridge.Run.Exec("net", "stop RustDesk", null, 30000);
                    AgentBridge.Run.Exec("net", "start RustDesk", null, 30000);
                    return "OK";
                case "LOG":
                    try
                    {
                        var lines = File.ReadAllLines(Paths.HostLog, Encoding.UTF8);
                        return string.Join("\u001f", lines.Skip(Math.Max(0, lines.Length - 200)).Reverse());
                    }
                    catch { return ""; }
            }
            return "ERR";
        }

        static string Clean(string s) { return (s ?? "").Replace("|", "/"); }

        // ---------- self-update ----------
        DateTime nextCheck = DateTime.UtcNow.AddMinutes(1);
        volatile string updState = "";
        volatile bool checking;
        static string RelaunchFlag { get { return Path.Combine(Paths.DataDir, "relaunch-window"); } }

        static byte[] Get(string url, int timeout, long max)
        {
            var rq = (HttpWebRequest)WebRequest.Create(url);
            rq.Timeout = timeout; rq.ReadWriteTimeout = timeout; rq.Proxy = null;
            using (var rs = rq.GetResponse())
            using (var st = rs.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                var buf = new byte[65536]; int n;
                while ((n = st.Read(buf, 0, buf.Length)) > 0) { ms.Write(buf, 0, n); if (ms.Length > max) throw new IOException("too large"); }
                return ms.ToArray();
            }
        }

        // Asks the admin laptop for the published version. Nothing happens unless it is newer and signed by the admin.
        void CheckUpdate()
        {
            string ip = Cfg.Get(cfg, "adminip", ""), pub = Cfg.Get(cfg, "signpub", "");
            if (ip == "" || pub == "") return;
            string url = "http://" + ip + ":" + Paths.UpdatePort;
            string m;
            updState = "checking";
            try { m = Encoding.UTF8.GetString(Get(url + "/manifest?v=" + AppVersion.V, 15000, 8192)); }
            catch { updState = "unreachable"; return; } // laptop closed or not reachable: try again later
            var l = m.Replace("\r", "").Split('\n');
            if (l.Length < 4) { updState = "unreachable"; return; }
            // line 5: a command IT sent to this PC
            string cmd = l.Length > 4 ? l[4].Trim() : "";
            // line 6: "allow|<addresses>|<signature>", the IT devices (phone) accepted besides the laptop
            if (l.Length > 5 && l[5].StartsWith("allow|"))
            {
                var a = l[5].Trim().Split('|');
                if (a.Length == 3 && Updates.AllowOk(a[1]) && Updates.VerifyAllow(pub, a[1], a[2]))
                {
                    if (a[1] != Cfg.Get(cfg, "allow", ""))
                    {
                        cfg["allow"] = a[1]; Cfg.Save(Paths.HostCfg, cfg);
                        Log("IT devices allowed to connect: " + (a[1] == "" ? "none" : a[1]));
                        Installer.ApplyOptions(Whitelist(), s => Log("RustDesk " + s.Trim()));
                    }
                }
                else Log("IT device list rejected: signature does not match");
            }
            if (cmd == "repair")
            {
                Log("IT requested the connection settings to be applied again");
                Installer.ApplyOptions(Whitelist(), s => Log("RustDesk " + s.Trim()));
                ApplyMode();
            }
            bool force = cmd == "update"; // IT asked for it: allowed even during a session
            if (force) Log("IT requested an update");
            if (!Updates.Newer(l[0], AppVersion.V)) { updState = "latest"; return; }
            if (!Updates.Verify(pub, l[0], l[1], l[3])) { updState = "rejected"; Log("Update " + l[0] + " rejected: signature does not match"); return; }
            long size;
            if (!long.TryParse(l[2], out size) || size <= 0 || size > 64L * 1024 * 1024) return;
            if (active && !force) { updState = "waiting"; nextCheck = DateTime.UtcNow.AddMinutes(1); return; } // never during a session
            byte[] data = Get(url + "/host.exe", 180000, size);
            if (data.Length != size || Updates.Sha(data) != l[1]) { updState = "rejected"; Log("Update " + l[0] + " rejected: file does not match"); return; }
            lock (gate) { if (active && !force) { updState = "waiting"; nextCheck = DateTime.UtcNow.AddMinutes(1); return; } }
            updState = "updating";
            Apply(data, l[0]);
        }

        // RustDesk accepts the admin laptop plus the IT devices the admin allowed.
        string Whitelist()
        {
            string ip = Cfg.Get(cfg, "adminip", ""), allow = Cfg.Get(cfg, "allow", "");
            return allow == "" ? ip : ip + "," + allow;
        }

        void Apply(byte[] data, string ver)
        {
            string cur = Paths.HostExe;
            string old = Path.Combine(Paths.HostDir, "AgentBridgeHost.old" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".exe");
            File.Move(cur, old); // the running file can be renamed, then the new one takes its name
            try { File.WriteAllBytes(cur, data); }
            catch (Exception e) { try { File.Move(old, cur); } catch { } Log("Update failed: " + e.Message); return; }
            Log("Updating to v" + ver);
            if (CloseWindows() > 0) try { File.WriteAllText(RelaunchFlag, "1"); } catch { }
            // restart the service on the new file a few seconds after this one stops
            Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 6 127.0.0.1 >nul & net start " + ServiceName) { CreateNoWindow = true, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden });
            Stop();
        }

        // Closes the employee windows; returns how many were open.
        public static int CloseWindows()
        {
            int n = 0, me = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcessesByName("AgentBridgeHost"))
                if (p.Id != me) try { p.Kill(); n++; } catch { }
            return n;
        }

        static void Cleanup()
        {
            try { foreach (var f in Directory.GetFiles(Paths.HostDir, "AgentBridgeHost.old*.exe")) try { File.Delete(f); } catch { } } catch { }
        }

        static void Log(string s)
        {
            try { File.AppendAllText(Paths.HostLog, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + "\r\n", Encoding.UTF8); } catch { }
        }
    }

    // The service runs as SYSTEM; after an update it reopens the employee window on the user's desktop.
    static class UserLaunch
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern uint WTSGetActiveConsoleSessionId();
        [System.Runtime.InteropServices.DllImport("wtsapi32.dll", SetLastError = true)] static extern bool WTSQueryUserToken(uint session, out IntPtr token);
        [System.Runtime.InteropServices.DllImport("userenv.dll", SetLastError = true)] static extern bool CreateEnvironmentBlock(out IntPtr env, IntPtr token, bool inherit);
        [System.Runtime.InteropServices.DllImport("userenv.dll")] static extern bool DestroyEnvironmentBlock(IntPtr env);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        struct STARTUPINFO { public int cb; public string reserved, desktop, title; public int x, y, w, h, xc, yc, fill, flags; public short show, r2; public IntPtr r3, hin, hout, herr; }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct PROCESS_INFORMATION { public IntPtr process, thread; public int pid, tid; }
        [System.Runtime.InteropServices.DllImport("advapi32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern bool CreateProcessAsUser(IntPtr token, string app, string cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

        public static void StartWindow(string exe)
        {
            IntPtr token = IntPtr.Zero, env = IntPtr.Zero;
            try
            {
                uint session = WTSGetActiveConsoleSessionId();
                if (session == 0xFFFFFFFF || !WTSQueryUserToken(session, out token)) return; // nobody signed in: the window opens at sign-in
                CreateEnvironmentBlock(out env, token, false);
                var si = new STARTUPINFO { cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(STARTUPINFO)), desktop = @"winsta0\default" };
                PROCESS_INFORMATION pi;
                if (CreateProcessAsUser(token, exe, "\"" + exe + "\"", IntPtr.Zero, IntPtr.Zero, false, 0x00000400 /* unicode env */, env, Path.GetDirectoryName(exe), ref si, out pi))
                { CloseHandle(pi.process); CloseHandle(pi.thread); }
            }
            catch { }
            finally { if (env != IntPtr.Zero) DestroyEnvironmentBlock(env); if (token != IntPtr.Zero) CloseHandle(token); }
        }
    }

    static class PipeClient
    {
        public static string Call(string cmd)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", Paths.Pipe, PipeDirection.InOut))
                {
                    c.Connect(700);
                    var w = new StreamWriter(c, new UTF8Encoding(false)) { AutoFlush = true };
                    var r = new StreamReader(c, Encoding.UTF8);
                    w.WriteLine(cmd);
                    return r.ReadLine();
                }
            }
            catch { return null; }
        }
    }

    // ---------------------------------------------------------------- employee window
    class HostForm : Form
    {
        Tr t = HostText.Make("en");
        NotifyIcon tray;
        System.Windows.Forms.Timer poll;
        volatile bool busy;
        string[] st;           // last status
        bool built;
        Panel banner;
        Label lblState, lblMode, lblOpen, lblFeedback, lblHeader;
        FlowLayoutPanel codeBox;
        TextBox codeInput;
        bool wasActive;

        public HostForm()
        {
            tray = new NotifyIcon { Icon = new System.Drawing.Icon(Theme.AppIcon, SystemInformation.SmallIconSize), Text = "Agent-bridge", Visible = true };
            tray.DoubleClick += delegate { ShowMe(); };
            poll = new System.Windows.Forms.Timer { Interval = 1500 };
            poll.Tick += delegate { Poll(); };
            poll.Start();
            Build();
            Poll();
        }

        protected override void SetVisibleCore(bool value)
        {
            // Start hidden in the tray when launched at sign-in.
            if (!IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        void ShowMe()
        {
            Show(); WindowState = FormWindowState.Normal; Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true; Hide();
                tray.ShowBalloonTip(2000, "Agent-bridge", t["hidden"], ToolTipIcon.Info);
                return;
            }
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        Label lblUpd;
        bool askedUpdate;

        void Build()
        {
            SuspendLayout();
            Controls.Clear();
            Theme.Form(this, t.Rtl, "Agent-bridge", 460, 600);
            var col = Theme.Column(20);
            Controls.Add(col);
            int w = 410;

            lblHeader = Theme.L("Agent-bridge", 9.5f, false, Theme.Muted);
            col.Controls.Add(lblHeader);

            banner = new FlowLayoutPanel { BackColor = Theme.LiveBg, AutoSize = true, MinimumSize = new Size(w, 0), Padding = new Padding(10), Margin = new Padding(0, 4, 0, 8), Visible = false, FlowDirection = FlowDirection.TopDown };
            banner.Controls.Add(Theme.L(t["live"], 12, true, Theme.Dark ? Color.White : Theme.Danger));
            var end = Theme.Btn(t["end"], false);
            end.BackColor = Theme.Danger; end.ForeColor = Color.White; end.FlatAppearance.BorderColor = Theme.Danger;
            end.Click += delegate { PipeClient.Call("END"); };
            banner.Controls.Add(end);
            col.Controls.Add(banner);

            lblState = Theme.Wrap(t["ready"], w, 18, Theme.Ok); lblState.Font = Theme.F(18, true);
            col.Controls.Add(lblState);
            lblMode = Theme.Wrap("", w, 10.5f, Theme.Text);
            col.Controls.Add(lblMode);

            codeBox = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 8, 0, 8), Visible = false };
            codeBox.Controls.Add(Theme.Wrap(t["typeCode"], w, 10.5f, Theme.Text));
            var row = Theme.Row();
            codeInput = Theme.Box(150);
            codeInput.MaxLength = 6;
            codeInput.Font = Theme.Px("Consolas", 18, FontStyle.Bold);
            codeInput.RightToLeft = RightToLeft.No;
            codeInput.TextAlign = HorizontalAlignment.Center;
            codeInput.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
            var allow = Theme.Btn(t["allow"], true);
            allow.Click += delegate { SendCode(); };
            codeInput.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) SendCode(); };
            row.Controls.Add(codeInput); row.Controls.Add(allow);
            codeBox.Controls.Add(row);
            var warn = Theme.Wrap(t["warn"], w, 9.5f, Theme.Warn);
            codeBox.Controls.Add(warn);
            lblFeedback = Theme.Wrap("", w, 10, Theme.Muted);
            lblFeedback.Visible = false; lblFeedback.TextChanged += delegate { lblFeedback.Visible = lblFeedback.Text.Length > 0; };
            codeBox.Controls.Add(lblFeedback);
            col.Controls.Add(codeBox);

            lblOpen = Theme.Wrap("", w, 10.5f, Theme.Ok);
            col.Controls.Add(lblOpen);

            var gapC = new Panel { Size = new Size(w, 6), BackColor = Color.Transparent, Margin = Padding.Empty };
            col.Controls.Add(gapC);
            col.Controls.Add(Theme.Check(t["c1"], w, 10, Theme.Muted));
            col.Controls.Add(Theme.Check(t["c2"], w, 10, Theme.Muted));
            col.Controls.Add(Theme.Check(t["c3"], w, 10, Theme.Muted));
            col.Controls.Add(new Panel { Size = new Size(w, 6), BackColor = Color.Transparent, Margin = Padding.Empty });

            var btns = Theme.Row();
            var log = Theme.Btn(t["log"], false);
            log.Click += delegate { ShowLog(); };
            var change = Theme.Btn(t["change"], false);
            change.Click += delegate { ChangeMode(); };
            var lang = Theme.Btn(t.Lang == "ar" ? "English" : "العربية", false);
            lang.Click += delegate { string l = t.Lang == "ar" ? "en" : "ar"; PipeClient.Call("LANG " + l); t = HostText.Make(l); Build(); Apply(); };
            var upd = Theme.Btn(t["checkUpd"], false);
            upd.Click += delegate { askedUpdate = true; PipeClient.Call("UPDATE"); lblUpd.Text = t["u_checking"]; };
            btns.WrapContents = true; btns.MaximumSize = new Size(w, 0); // wraps to a second line instead of running off the edge
            btns.Controls.Add(log); btns.Controls.Add(change); btns.Controls.Add(upd); btns.Controls.Add(lang);
            col.Controls.Add(btns);
            lblUpd = Theme.Wrap(string.Format(t["verLbl"], AppVersion.V), w, 9, Theme.Muted);
            col.Controls.Add(lblUpd);

            var menu = new ContextMenuStrip();
            menu.Items.Add(t["open"], null, delegate { ShowMe(); });
            menu.Items.Add(t["end"], null, delegate { PipeClient.Call("END"); });
            tray.ContextMenuStrip = menu;
            ResumeLayout();
            if (IsHandleCreated) Theme.Fit(this);
            built = true;
        }

        void Poll()
        {
            if (busy) return;
            busy = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                string r = PipeClient.Call("STATUS");
                try { BeginInvoke((Action)delegate { st = r == null ? null : r.Split('|'); busy = false; Apply(); }); }
                catch { busy = false; }
            });
        }

        void Apply()
        {
            if (!built) return;
            if (st == null || st.Length < 9)
            {
                bool inst = System.IO.File.Exists(Paths.HostCfg);
                lblState.Text = t[inst ? "down" : "notInst"]; lblState.ForeColor = Theme.Danger;
                lblMode.Text = t[inst ? "downD" : "notInstD"]; codeBox.Visible = false; banner.Visible = false; lblOpen.Text = ""; lblOpen.Visible = false;
                Theme.Refit(this);
                return;
            }
            if (st[1] != t.Lang) { t = HostText.Make(st[1]); Build(); }
            // update status, shown after the employee pressed "Check for updates"
            string us = st.Length > 9 ? st[9] : "";
            if (askedUpdate && us.Length > 0) lblUpd.Text = string.Format(t["verLbl"], AppVersion.V) + "\r\n" + t["u_" + us];
            string mode = st[0];
            bool live = st[2] == "1";
            int openSecs = int.Parse(st[3]);
            int lockSecs = int.Parse(st[4]);
            lblHeader.Text = "Agent-bridge · " + st[7];
            lblState.Text = t["ready"]; lblState.ForeColor = Theme.Ok;
            lblMode.Text = mode == "open" ? t["modeOpen"] : t["modeCode"];
            banner.Visible = live;
            codeBox.Visible = mode == "code" && !live;
            lblOpen.Text = openSecs > 0 && !live ? string.Format(t["openFor"], openSecs) : "";
            lblOpen.Visible = lblOpen.Text.Length > 0;
            if (lockSecs > 0) lblFeedback.Text = t["locked"];
            // always open: the session is shown only in the tray icon next to the clock, the window opens when someone opens it
            if (st[6] == "1" || (live && !wasActive && mode != "open"))
            {
                ShowMe();
                if (live) tray.ShowBalloonTip(4000, "Agent-bridge", t["live"], ToolTipIcon.Warning);
            }
            wasActive = live;
            tray.Text = live ? "Agent-bridge · " + t["live"] : "Agent-bridge";
            Theme.Refit(this); // the banner, the code box and the update line change the height
        }

        void SendCode()
        {
            string code = codeInput.Text.Trim();
            if (code.Length != 6) return;
            string r = PipeClient.Call("CODE " + code) ?? "";
            codeInput.Text = "";
            if (r == "OK") { lblFeedback.Text = ""; Poll(); }
            else if (r == "LOCKED") lblFeedback.Text = t["locked"];
            else if (r.StartsWith("BAD")) lblFeedback.Text = string.Format(t["bad"], r.Substring(4));
        }

        void ChangeMode()
        {
            if (st == null) return;
            if (st[0] == "open")
            {
                if (MessageBox.Show(this, t["toCode"], "Agent-bridge", MessageBoxButtons.YesNo) == DialogResult.Yes) PipeClient.Call("MODE code");
            }
            else
            {
                string code = Prompt(t["toOpen"]);
                if (string.IsNullOrEmpty(code)) return;
                string r = PipeClient.Call("MODE open " + code) ?? "";
                if (r == "LOCKED") MessageBox.Show(this, t["locked"], "Agent-bridge");
                else if (r.StartsWith("BAD")) MessageBox.Show(this, string.Format(t["bad"], r.Substring(4)), "Agent-bridge");
            }
            Poll();
        }

        string Prompt(string text)
        {
            using (var f = new Form())
            {
                Theme.Form(f, t.Rtl, "Agent-bridge", 360, 170);
                var col = Theme.Column(16);
                f.Controls.Add(col);
                col.Controls.Add(Theme.Wrap(text, 320, 10.5f, Theme.Text));
                var box = Theme.Box(150);
                box.MaxLength = 6; box.RightToLeft = RightToLeft.No; box.Font = Theme.Px("Consolas", 16, FontStyle.Bold);
                col.Controls.Add(box);
                var ok = Theme.Btn(t["ok"], true);
                ok.DialogResult = DialogResult.OK;
                col.Controls.Add(ok);
                f.AcceptButton = ok;
                return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }

        void ShowLog()
        {
            string r = PipeClient.Call("LOG") ?? "";
            using (var f = new Form())
            {
                Theme.Form(f, t.Rtl, t["log"], 560, 420);
                var box = new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, BackColor = Theme.Bar, ForeColor = Theme.Text, Font = Theme.Px("Consolas", 9.5f), RightToLeft = RightToLeft.No, Text = r.Replace("\u001f", "\r\n") };
                f.Controls.Add(box);
                f.ShowDialog(this);
            }
        }
    }
}
