// Agent-bridge Controller — runs only on the admin's laptop.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using Thread = System.Threading.Thread;
using ThreadPool = System.Threading.ThreadPool;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AgentBridge
{
    static class ControllerProgram
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--list")
            {
                foreach (var d in Devices.Load()) Console.WriteLine(d.Name + "\t" + d.Ip + "\t" + (d.Online ? "online" : "offline"));
                return 0;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var cfg = Store.Load();
            if (cfg == null)
            {
                var setup = new SetupForm();
                Application.Run(setup);
                cfg = Store.Load();
                if (cfg == null) return 0;
            }
            Application.Run(new MainForm(cfg));
            return 0;
        }
    }

    static class CText
    {
        public static Tr Make(string lang)
        {
            var t = new Tr(lang);
            t.Add("setup", "الإعداد الأولي", "Initial setup");
            t.Add("company", "اسم الشركة", "Company name");
            t.Add("admin", "اسم المسؤول الظاهر للموظفين", "Administrator name shown to employees");
            t.Add("authkey", "مفتاح مصادقة Tailscale", "Tailscale auth key");
            t.Add("authkeyD", "من لوحة Tailscale: Settings ← Keys ← Generate auth key مع تفعيل Reusable وإضافة الوسم tag:agent-host", "In the Tailscale console: Settings → Keys → Generate auth key, with Reusable enabled and the tag tag:agent-host");
            t.Add("defMode", "طريقة الوصول الافتراضية في شاشة التثبيت", "Default access method on the install screen");
            t.Add("defCode", "بموافقة الموظف ورمز تحقق", "Employee approval and verification code");
            t.Add("defOpen", "وصول دائم", "Unattended access");
            t.Add("save", "حفظ", "Save");
            t.Add("noTs", "Tailscale غير مشغّل على هذا الجهاز، يُرجى تشغيله وتسجيل الدخول ثم إعادة المحاولة", "Tailscale is not running on this computer, please start it, sign in and try again");
            t.Add("need", "يُرجى إدخال اسم الشركة ومفتاح المصادقة", "Please enter the company name and the auth key");
            t.Add("panel", "لوحة التحكم", "Control panel");
            t.Add("devices", "أجهزة الشركة", "Company devices");
            t.Add("name", "الجهاز", "Device");
            t.Add("ip", "العنوان", "Address");
            t.Add("state", "الحالة", "Status");
            t.Add("os", "نظام التشغيل", "Operating system");
            t.Add("online", "متصل", "Online");
            t.Add("offline", "غير متصل", "Offline");
            t.Add("refresh", "تحديث", "Refresh");
            t.Add("connect", "اتصال (وصول دائم)", "Connect (unattended access)");
            t.Add("code", "إنشاء رمز تحقق", "Generate verification code");
            t.Add("connectCode", "اتصال برمز التحقق", "Connect with verification code");
            t.Add("package", "إنشاء حزمة التثبيت", "Create install package");
            t.Add("version", "الإصدار", "Version");
            t.Add("updNow", "تحديث الآن", "Update now");
            t.Add("cancel", "إلغاء", "Cancel");
            t.Add("swOk", "مثبت", "Installed");
            t.Add("swMissing", "غير مثبت", "Not installed");
            t.Add("logEmpty", "لا توجد اتصالات مسجلة بعد", "No connections recorded yet");
            t.Add("close", "إغلاق", "Close");
            t.Add("copy", "نسخ", "Copy");
            t.Add("allowTitle", "أجهزة المسؤول المصرح لها", "Authorized admin devices");
            t.Add("allowD", "اختر أجهزتك المسجلة في الشبكة التي يُسمح لها بالاتصال بأجهزة الموظفين إلى جانب هذا الجهاز، ويصل التغيير إلى الأجهزة خلال دقيقتين أثناء تشغيل لوحة التحكم", "Choose your network devices that may connect to employee computers in addition to this one, the change reaches the computers within two minutes while the controller is running");
            t.Add("allowNone", "لم يُعثر على أجهزة أخرى لك في الشبكة، ثبّت تطبيق Tailscale على الجوال وسجّل الدخول بالحساب نفسه ثم أعد المحاولة", "No other devices of yours were found on the network, install Tailscale on the phone, sign in with the same account and try again");
            t.Add("allowSaved", "تم الحفظ، وستعتمد الأجهزة القائمة الجديدة خلال دقيقتين", "Saved, the computers will apply the new list within two minutes");
            t.Add("allowCard", "الوصول من الجوال", "Phone access");
            t.Add("allowCardD", "الأجهزة الإضافية التي يُسمح لها بالاتصال", "Additional devices allowed to connect");
            t.Add("allowN", "الأجهزة المصرح لها: {0}", "Authorized devices: {0}");
            t.Add("allowNoneSet", "لا توجد أجهزة إضافية مصرح لها", "No additional devices are authorized");
            t.Add("allowBtn", "إدارة الأجهزة", "Manage devices");
            t.Add("phoneMenu", "بيانات الاتصال من الجوال", "Phone connection details");
            t.Add("phoneTitle", "بيانات الاتصال من الجوال", "Phone connection details");
            t.Add("phoneD", "أدخل العنوان في تطبيق RustDesk على الجوال، ثم أدخل كلمة المرور وفعّل خيار تذكّرها", "Enter the address in RustDesk on the phone, then enter the password and choose to remember it");
            t.Add("phoneAddr", "العنوان", "Address");
            t.Add("phonePw", "كلمة المرور (وضع الوصول الدائم)", "Password (unattended access)");
            t.Add("phoneWarn", "لم يُصرَّح لأي جوال بعد، أضفه من الإعدادات ضمن «الوصول من الجوال»", "No phone is authorized yet, add it in Settings under Phone access");
            t.Add("repair", "إعادة ضبط إعدادات الاتصال", "Reapply connection settings");
            t.Add("updAll", "تحديث جميع الأجهزة الآن", "Update all devices now");
            t.Add("cmdSent", "سيُنفَّذ الأمر على {0} خلال دقيقتين كحد أقصى", "The command will run on {0} within two minutes");
            t.Add("cmdSentAll", "سيتم تحديث {0} من الأجهزة المتصلة خلال دقيقتين كحد أقصى", "{0} online devices will update within two minutes");
            t.Add("cmdOffline", "الجهاز غير متصل، وسيُنفَّذ الأمر عند اتصاله أثناء تشغيل هذا البرنامج", "The device is offline, the command will run when it connects while this application is open");
            t.Add("updTitle", "التحديث التلقائي", "Automatic updates");
            t.Add("updD", "أثناء تشغيل هذا البرنامج تحصل الأجهزة على أحدث إصدار من برنامج المضيف وتثبّته بعد التحقق من توقيعه، ولا يتم التحديث أثناء أي جلسة نشطة", "While this application is running, computers receive the latest host version and install it after verifying its signature, never during an active session");
            t.Add("updVer", "الإصدار المنشور: {0}\r\nالأجهزة المحدّثة: {1} من أصل {2}", "Published version: {0}\r\nUp to date: {1} of {2}");
            t.Add("updNone", "ملف AgentBridgeHost.exe غير موجود بجانب البرنامج", "AgentBridgeHost.exe was not found next to this application");
            t.Add("updOn", "خدمة التحديث تعمل عبر Tailscale", "Update service running over Tailscale");
            t.Add("updOff", "خدمة التحديث متوقفة، تحقق من تشغيل Tailscale على هذا الجهاز", "Update service stopped, check that Tailscale is running on this computer");
            t.Add("updFw", "السماح عبر جدار الحماية", "Allow through the firewall");
            t.Add("package7", "حزمة Windows 7", "Windows 7 package");
            t.Add("package7D", "مخصصة للأجهزة العاملة بنظام Windows 7، وتتضمن آخر إصدار متوافق من Tailscale وتحديث Microsoft المطلوب وإصدار RustDesk بنظام 32 بت، ولا تدعم التحديث التلقائي لعدم توافق الإصدارات الأحدث مع هذا النظام", "For computers running Windows 7, with the last compatible Tailscale release, the required Microsoft update and the 32-bit RustDesk build, without automatic updates since newer releases do not support this system");
            t.Add("pkgMissing", "الملفات التالية غير موجودة في مجلد installers:\r\n{0}\r\n\r\nسيتم تنزيلها من المصدر الرسمي أثناء التثبيت، هل تريد المتابعة؟", "The following files are missing from the installers folder:\r\n{0}\r\n\r\nThey will be downloaded from the official source during installation, continue?");
            t.Add("pkgWait", "جارٍ إنشاء الحزمة", "Creating the package");
            t.Add("pick", "يُرجى اختيار جهاز من القائمة", "Please select a device from the list");
            t.Add("codeFor", "رمز التحقق لـ {0}: {1}   · يتجدد بعد {2} ثانية", "Verification code for {0}: {1}   · renews in {2}s");
            t.Add("codeHelp", "شارك الرمز مع الموظف، وبعد إدخاله اضغط «اتصال برمز التحقق» خلال دقيقة", "Share the code with the employee, then press “Connect with verification code” within a minute");
            t.Add("noRd", "RustDesk غير مثبت على هذا الجهاز، ويمكن تنزيل ملف x86_64.msi من github.com/rustdesk/rustdesk/releases", "RustDesk is not installed on this computer, download x86_64.msi from github.com/rustdesk/rustdesk/releases");
            t.Add("pkgDone", "تم إنشاء الحزمة:\r\n{0}\r\n\r\nتحتوي الحزمة على مفتاح الشبكة والمفتاح السري، لذا تجب مشاركتها بشكل خاص فقط، وتُحذف هذه البيانات منها تلقائياً بعد التثبيت", "Package created:\r\n{0}\r\n\r\nIt contains the network key and the secret, share it privately only, they are removed automatically after installation");
            t.Add("me", "هذا الجهاز · {0}", "This computer · {0}");
            t.Add("themeD", "الوضع الداكن", "Dark mode");
            t.Add("themeL", "الوضع الفاتح", "Light mode");
            t.Add("viewGrid", "شبكة", "Grid");
            t.Add("viewList", "قائمة", "List");
            t.Add("statAll", "إجمالي الأجهزة", "Total devices");
            t.Add("statFavs", "{0} في المفضلة", "{0} in favorites");
            t.Add("statOnline", "المتصلة الآن", "Online now");
            t.Add("statOff", "{0} غير متصل", "{0} offline");
            t.Add("statConn", "الاتصالات", "Connections");
            t.Add("stat7", "آخر 7 أيام", "Last 7 days");
            t.Add("yourAddr", "عنوان هذا الجهاز", "This computer's address");
            t.Add("devices", "أجهزة الشركة", "Company devices");
            t.Add("search", "ابحث باسم الجهاز أو عنوانه، واضغط Enter للاتصال", "Search by device name or address, press Enter to connect");
            t.Add("noMatch", "لا توجد نتائج مطابقة", "No matching devices");
            t.Add("newKey", "تحديث مفتاح الشبكة", "Update network key");
            t.Add("newKeyD", "الصق مفتاح المصادقة الجديد من لوحة Tailscale مع تفعيل Reusable والوسم tag:agent-host، ولا يؤثر ذلك على الأجهزة المثبتة مسبقاً", "Paste the new auth key from Tailscale with Reusable and the tag tag:agent-host, installed computers are not affected");
            t.Add("keySaved", "تم حفظ المفتاح، ويلزم إنشاء حزمة تثبيت جديدة للأجهزة الجديدة", "Key saved, create a new install package for new computers");
            t.Add("keyOld", "مضى على مفتاح الشبكة {0} يوماً ومن المرجح انتهاء صلاحيته (الحد الأقصى 90 يوماً)، يُنصح بتحديثه أولاً، هل تريد المتابعة؟", "The network key is {0} days old and has likely expired (maximum 90 days), updating it first is recommended, continue?");
            t.Add("navDevices", "الأجهزة", "Devices");
            t.Add("navFavs", "المفضلة", "Favorites");
            t.Add("navLog", "سجل الاتصالات", "Connection log");
            t.Add("navInstall", "التثبيت والمفتاح", "Install & key");
            t.Add("navSettings", "الإعدادات", "Settings");
            t.Add("seen", "آخر ظهور", "Last seen");
            t.Add("note", "ملاحظة", "Note");
            t.Add("now", "الآن", "Now");
            t.Add("agoM", "منذ {0} دقيقة", "{0} min ago");
            t.Add("agoH", "منذ {0} ساعة", "{0} h ago");
            t.Add("agoD", "منذ {0} يوم", "{0} days ago");
            t.Add("rename", "إعادة تسمية", "Rename");
            t.Add("renameD", "اسم مخصص يظهر في هذه اللوحة فقط، ويبقى اسم الجهاز في الشبكة {0}، واترك الحقل فارغاً لاستعادة الاسم الأصلي", "A custom name shown in this console only, the network name remains {0}, leave empty to restore the original name");
            t.Add("noteEdit", "ملاحظة", "Note");
            t.Add("noteD", "ملاحظة تظهر في القائمة ويمكن البحث بها", "A note shown in the list and included in search");
            t.Add("favToggle", "المفضلة ★", "Favorite ★");
            t.Add("favOn", "إضافة إلى المفضلة ★", "Add to favorites ★");
            t.Add("favOff", "إزالة من المفضلة", "Remove from favorites");
            t.Add("hide", "إخفاء من القائمة", "Hide from list");
            t.Add("hideQ", "هل تريد إخفاء {0} من القائمة؟ يبقى الجهاز في الشبكة ويمكن استعادته من الإعدادات", "Hide {0} from the list? It remains on the network and can be restored from Settings");
            t.Add("removeNet", "إزالة من الشبكة", "Remove from network");
            t.Add("removeQ", "تتم إزالة {0} من لوحة Tailscale حيث يظهر باسم {1}: Machines ← ⋯ ← Remove، هل تريد فتح اللوحة؟", "{0} is removed from the Tailscale console, where it appears as {1}: Machines → ⋯ → Remove, open the console?");
            t.Add("copyIp", "نسخ العنوان", "Copy address");
            t.Add("details", "التفاصيل", "Details");
            t.Add("tsName", "الاسم في الشبكة", "Network name");
            t.Add("noFavs", "لا توجد أجهزة في المفضلة، انقر بزر الفأرة الأيمن على أي جهاز واختر «إضافة إلى المفضلة»", "No favorite devices, right-click a device and choose “Add to favorites”");
            t.Add("when", "الوقت", "Time");
            t.Add("how", "الطريقة", "Method");
            t.Add("logD", "يُسجَّل هنا كل اتصال يتم من هذا الجهاز، ويحتفظ كل جهاز مضيف بسجل جلسات خاص به", "Every connection made from this computer is recorded here, and each host keeps its own session log");
            t.Add("installD", "حزمة مضغوطة تحتوي على برنامج المضيف وإعدادات الشركة، تُثبَّت بفك الضغط وتشغيل AgentBridgeHost.exe، وتجب مشاركتها بشكل خاص لاحتوائها على مفتاح الشبكة", "A zip package with the host application and company settings, installed by extracting it and running AgentBridgeHost.exe, share it privately as it contains the network key");
            t.Add("keyTitle", "مفتاح الشبكة", "Network key");
            t.Add("keyAge", "مضى على المفتاح {0} يوماً، ويتبقى على انتهائه {1} يوماً تقريباً، ولا يؤثر انتهاؤه على الأجهزة المثبتة", "The key is {0} days old with about {1} days remaining, expiry does not affect installed computers");
            t.Add("keyUnknown", "تاريخ إنشاء المفتاح غير معروف، ويُنصح بتحديثه", "Key creation date unknown, updating it is recommended");
            t.Add("look", "المظهر", "Appearance");
            t.Add("org", "بيانات الشركة", "Organization");
            t.Add("editCompany", "اسم الشركة", "Company name");
            t.Add("editAdmin", "اسم المسؤول", "Administrator name");
            t.Add("defModeBtn", "تغيير طريقة الوصول الافتراضية", "Change default access method");
            t.Add("orgD", "تُطبَّق هذه التغييرات على الحزم الجديدة فقط", "These changes apply to new packages only");
            t.Add("defModeNow", "طريقة الوصول الافتراضية في شاشة التثبيت: {0}", "Default access method on the install screen: {0}");
            t.Add("hiddenTitle", "الأجهزة المخفية", "Hidden devices");
            t.Add("hiddenN", "عدد الأجهزة المخفية: {0}", "Hidden devices: {0}");
            t.Add("unhide", "إظهار جميع الأجهزة المخفية", "Show all hidden devices");
            t.Add("checks", "حالة البرامج على هذا الجهاز", "Software on this computer");            t.Add("empty", "لا توجد أجهزة بعد، ابدأ بإنشاء حزمة تثبيت وتثبيتها على الجهاز المطلوب", "No devices yet, create an install package and run it on the target computer");
            return t;
        }
    }

    // Controller settings, encrypted for the current Windows user (DPAPI).
    static class Store
    {
        // AGENTBRIDGE_DATA points tests at a throwaway folder so they never touch the real settings.
        static string Dir
        {
            get
            {
                string t = Environment.GetEnvironmentVariable("AGENTBRIDGE_DATA");
                return string.IsNullOrEmpty(t) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AgentBridge") : t;
            }
        }
        static string FileP { get { return Path.Combine(Dir, "controller.dat"); } }

        public static Dictionary<string, string> Load()
        {
            if (!File.Exists(FileP)) return null;
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(FileP), Encoding.UTF8.GetBytes("Agent-bridge"), DataProtectionScope.CurrentUser);
            return Cfg.Parse(Encoding.UTF8.GetString(plain));
        }

        public static void Save(Dictionary<string, string> d)
        {
            Directory.CreateDirectory(Dir);
            var enc = ProtectedData.Protect(Encoding.UTF8.GetBytes(Cfg.Format(d)), Encoding.UTF8.GetBytes("Agent-bridge"), DataProtectionScope.CurrentUser);
            File.WriteAllBytes(FileP, enc);
        }
    }

    class Device
    {
        public string Name, Host, Ip, Os, RawName, Note = "", Ver = "";
        public bool Online, Fav;
        public DateTime LastSeen;
    }

    static class Devices
    {
        public static string SelfIp()
        {
            if (!File.Exists(Paths.Tailscale)) return null;
            var o = Run.Capture(Paths.Tailscale, "ip -4", 15000).Trim();
            return o.StartsWith("100.") ? o.Split('\n')[0].Trim() : null;
        }

        public static List<Device> Load()
        {
            var list = new List<Device>();
            if (!File.Exists(Paths.Tailscale)) return list;
            string json = Run.Capture(Paths.Tailscale, "status --json", 20000);
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = js.DeserializeObject(json) as Dictionary<string, object>;
            if (root == null || !root.ContainsKey("Peer") || root["Peer"] == null) return list;
            foreach (var kv in (Dictionary<string, object>)root["Peer"])
            {
                var p = kv.Value as Dictionary<string, object>;
                if (p == null) continue;
                var tags = p.ContainsKey("Tags") ? p["Tags"] as IEnumerable : null;
                bool isHost = tags != null && tags.Cast<object>().Any(x => (x as string) == Paths.HostTag);
                if (!isHost) continue;
                var ips = p.ContainsKey("TailscaleIPs") ? (p["TailscaleIPs"] as IEnumerable) : null;
                string ip = ips == null ? "" : ips.Cast<object>().Select(x => x as string).FirstOrDefault(x => x != null && x.StartsWith("100.")) ?? "";
                string dns = p.ContainsKey("DNSName") ? (p["DNSName"] as string ?? "") : "";
                string hostName = p.ContainsKey("HostName") ? (p["HostName"] as string ?? "") : "";
                list.Add(new Device
                {
                    Name = Crypto.Norm(dns.Length > 0 ? dns : hostName).ToUpperInvariant(),
                    Host = hostName.Length > 0 ? Crypto.Norm(hostName) : Crypto.Norm(dns),
                    Ip = ip,
                    Os = p.ContainsKey("OS") ? (p["OS"] as string ?? "") : "",
                    Online = p.ContainsKey("Online") && p["Online"] is bool && (bool)p["Online"],
                    LastSeen = Seen(p),
                });
            }
            foreach (var d in list) d.RawName = d.Name;
            return list.OrderByDescending(d => d.Online).ThenBy(d => d.Name).ToList();
        }

        // The admin's own Tailscale devices (phone, tablet, other computers): untagged peers of the same user.
        public static List<Device> Mine()
        {
            var list = new List<Device>();
            if (!File.Exists(Paths.Tailscale)) return list;
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var root = js.DeserializeObject(Run.Capture(Paths.Tailscale, "status --json", 20000)) as Dictionary<string, object>;
            if (root == null || !(root.ContainsKey("Peer") && root["Peer"] is Dictionary<string, object>)) return list;
            var self = root.ContainsKey("Self") ? root["Self"] as Dictionary<string, object> : null;
            string me = self != null && self.ContainsKey("UserID") ? Convert.ToString(self["UserID"]) : "";
            foreach (var kv in (Dictionary<string, object>)root["Peer"])
            {
                var p = kv.Value as Dictionary<string, object>;
                if (p == null) continue;
                var tags = p.ContainsKey("Tags") ? p["Tags"] as IEnumerable : null;
                if (tags != null && tags.Cast<object>().Any()) continue;
                if (me != "" && (!p.ContainsKey("UserID") || Convert.ToString(p["UserID"]) != me)) continue;
                var ips = p.ContainsKey("TailscaleIPs") ? (p["TailscaleIPs"] as IEnumerable) : null;
                string ip = ips == null ? "" : ips.Cast<object>().Select(x => x as string).FirstOrDefault(x => x != null && x.StartsWith("100.")) ?? "";
                if (ip == "") continue;
                string dns = p.ContainsKey("DNSName") ? (p["DNSName"] as string ?? "") : "";
                string hostName = p.ContainsKey("HostName") ? (p["HostName"] as string ?? "") : "";
                list.Add(new Device
                {
                    Name = Crypto.Norm(dns.Length > 0 ? dns : hostName),
                    Ip = ip,
                    Os = p.ContainsKey("OS") ? (p["OS"] as string ?? "") : "",
                    Online = p.ContainsKey("Online") && p["Online"] is bool && (bool)p["Online"],
                });
            }
            return list.OrderBy(d => d.Name).ToList();
        }

        static DateTime Seen(Dictionary<string, object> p)
        {
            DateTime v;
            var s = p.ContainsKey("LastSeen") ? p["LastSeen"] as string : null;
            return s != null && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out v) ? v.ToUniversalTime() : DateTime.MinValue;
        }
    }

    class SetupForm : Form
    {
        Tr t = CText.Make("ar");

        public SetupForm() { Build(); }

        void Build()
        {
            Controls.Clear();
            Theme.Form(this, t.Rtl, "Agent-bridge · " + t["setup"], 520, 600);
            var col = Theme.Column(24);
            Controls.Add(col);
            int w = 460;
            var langs = Theme.Row();
            var ar = Theme.Btn("العربية", t.Lang == "ar");
            var en = Theme.Btn("English", t.Lang == "en");
            ar.Click += delegate { t = CText.Make("ar"); Build(); };
            en.Click += delegate { t = CText.Make("en"); Build(); };
            langs.Controls.Add(ar); langs.Controls.Add(en);
            col.Controls.Add(langs);
            col.Controls.Add(Theme.L("Agent-bridge · " + t["setup"], 15, true, Theme.Text));

            col.Controls.Add(Theme.L(t["company"], 10.5f, false, Theme.Text));
            var company = Theme.Box(w); col.Controls.Add(company);
            col.Controls.Add(Theme.L(t["admin"], 10.5f, false, Theme.Text));
            var admin = Theme.Box(w); admin.Text = "IT"; col.Controls.Add(admin);
            col.Controls.Add(Theme.L(t["authkey"], 10.5f, false, Theme.Text));
            col.Controls.Add(Theme.Wrap(t["authkeyD"], w, 9, Theme.Muted));
            var key = Theme.Box(w); key.UseSystemPasswordChar = true; key.RightToLeft = RightToLeft.No; col.Controls.Add(key);
            col.Controls.Add(Theme.L(t["defMode"], 10.5f, false, Theme.Text));
            var rc = new RadioButton { Text = t["defCode"], Checked = true, AutoSize = true, ForeColor = Theme.Text };
            var ro = new RadioButton { Text = t["defOpen"], AutoSize = true, ForeColor = Theme.Text };
            col.Controls.Add(rc); col.Controls.Add(ro);
            var save = Theme.Btn(t["save"], true);
            col.Controls.Add(save);
            save.Click += delegate
            {
                if (company.Text.Trim() == "" || !key.Text.Trim().StartsWith("tskey-")) { MessageBox.Show(this, t["need"]); return; }
                string ip = Devices.SelfIp();
                if (ip == null) { MessageBox.Show(this, t["noTs"]); return; }
                var d = new Dictionary<string, string>();
                d["company"] = company.Text.Trim();
                d["admin"] = admin.Text.Trim() == "" ? "IT" : admin.Text.Trim();
                d["authkey"] = key.Text.Trim();
                d["keydate"] = DateTime.UtcNow.ToString("yyyy-MM-dd");
                d["secret"] = Crypto.NewSecret();
                d["adminip"] = ip;
                d["lang"] = t.Lang;
                d["defaultMode"] = ro.Checked ? "open" : "code";
                Store.Save(d);
                Close();
            };
            if (IsHandleCreated) Theme.Fit(this); // rebuilt for another language
        }
    }

    class MainForm : Form
    {
        readonly Dictionary<string, string> cfg;
        Tr t;
        string page = "devices";
        readonly Dictionary<string, Panel> pages = new Dictionary<string, Panel>();
        readonly Dictionary<string, NavItem> nav = new Dictionary<string, NavItem>();
        Theme.RowList logList;
        Label updState;
        Control updCard;
        Label pageTitle, codeLbl, help, keyAge, hiddenLbl, allowLbl, rdState, tsState;
        StatCard stAll, stOn, stConn;
        readonly Dictionary<string, string> titles = new Dictionary<string, string>();
        TextBox search;
        List<Device> devs = new List<Device>();
        Device sel;
        Timer codeTimer;
        Device codeDev;

        static string LogFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"AgentBridge\connections.log"); } }

        public MainForm(Dictionary<string, string> cfg)
        {
            this.cfg = cfg;
            t = CText.Make(Cfg.Get(cfg, "lang", "ar"));
            if (cfg.ContainsKey("theme")) Theme.Dark = cfg["theme"] == "dark";
            Build();
            Reload();
            StartUpdates();
        }

        // ---------- host updates ----------
        // The host app next to this controller is the version every PC should run. It is signed here
        // with the admin key and served to the PCs over Tailscale only; each PC checks the signature.
        string publishedVer = "";

        void StartUpdates()
        {
            try
            {
                if (!cfg.ContainsKey("signkey"))
                {
                    string pub, priv; Updates.NewKeys(out pub, out priv);
                    cfg["signkey"] = priv; cfg["signpub"] = pub; Save();
                }
                string ver;
                byte[] data = HostBin(out ver);
                if (data != null)
                {
                    string sha = Updates.Sha(data);
                    UpdateServer.Publish(data, ver + "\n" + sha + "\n" + data.Length + "\n" + Updates.Sign(cfg["signkey"], ver, sha));
                    publishedVer = ver;
                }
                PublishAllow();
                UpdateServer.Start(Cfg.Get(cfg, "adminip", ""));
            }
            catch (Exception e) { UpdateServer.Problem = e.Message; }
        }

        // The host app built together with this controller travels inside it; a newer AgentBridgeHost.exe placed next to it wins.
        static byte[] HostBin(out string ver)
        {
            ver = AppVersion.V;
            byte[] data = null;
            using (var st = typeof(MainForm).Assembly.GetManifestResourceStream("host-exe"))
                if (st != null) using (var ms = new MemoryStream()) { st.CopyTo(ms); data = ms.ToArray(); }
            string file = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "AgentBridgeHost.exe");
            if (File.Exists(file))
            {
                string fv = FileVersionInfo.GetVersionInfo(file).FileVersion ?? "";
                if (data == null || Updates.Newer(fv, ver)) { data = File.ReadAllBytes(file); ver = fv; }
            }
            return data;
        }

        // The IT devices every PC accepts besides this laptop, signed and handed out with each update check.
        void PublishAllow()
        {
            string csv = Cfg.Get(cfg, "allow", "");
            UpdateServer.Allow = "allow|" + csv + "|" + Updates.SignAllow(cfg["signkey"], csv);
        }

        void ManageAllowed()
        {
            var mine = Devices.Mine();
            var cur = new HashSet<string>(Cfg.Get(cfg, "allow", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            var names = Cfg.Get(cfg, "allowNames", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Split('=')).Where(x => x.Length == 2).GroupBy(x => x[0]).ToDictionary(g => g.Key, g => g.First()[1]);
            // keep allowed devices that are no longer listed by Tailscale, so they can still be removed
            foreach (var ip in cur) if (!mine.Any(m => m.Ip == ip)) mine.Add(new Device { Ip = ip, Name = names.ContainsKey(ip) ? names[ip] : ip, Os = "" });
            using (var f = new Form())
            {
                Theme.Form(f, t.Rtl, t["allowTitle"], 460, 420);
                var col = Theme.Column(16);
                f.Controls.Add(col);
                col.Controls.Add(Theme.Wrap(t["allowD"], 420, 9.5f, Theme.Muted));
                var boxes = new List<CheckBox>();
                if (mine.Count == 0) col.Controls.Add(Theme.Wrap(t["allowNone"], 420, 10, Theme.Text));
                foreach (var m in mine)
                {
                    var cb = new CheckBox
                    {
                        Text = m.Name + "   ·   " + m.Ip + (m.Os.Length > 0 ? "   ·   " + m.Os : ""),
                        Checked = cur.Contains(m.Ip), AutoSize = true, Font = Theme.F(10, false),
                        ForeColor = Theme.Text, BackColor = Theme.Bg, Tag = m, Margin = new Padding(0, 4, 0, 4),
                        RightToLeft = t.Rtl ? RightToLeft.Yes : RightToLeft.No
                    };
                    boxes.Add(cb); col.Controls.Add(cb);
                }
                var row = Theme.Row();
                var ok = Theme.Btn(t["save"], true);
                ok.Click += delegate
                {
                    var on = boxes.Where(b => b.Checked).Select(b => (Device)b.Tag).Take(10).ToList();
                    cfg["allow"] = string.Join(",", on.Select(d => d.Ip));
                    cfg["allowNames"] = string.Join(",", on.Select(d => d.Ip + "=" + d.Name.Replace(",", " ").Replace("=", " ")));
                    Save(); PublishAllow(); FillSettings();
                    MessageBox.Show(f, t["allowSaved"], "Agent-bridge");
                    f.Close();
                };
                var cancel = Theme.Btn(t["cancel"], false);
                cancel.Click += delegate { f.Close(); };
                row.Controls.Add(ok); row.Controls.Add(cancel);
                col.Controls.Add(row);
                f.ShowDialog(this);
            }
        }

        // Address and password to type in RustDesk on the phone; RustDesk can remember them afterwards.
        void PhoneInfo(Device d)
        {
            string pw = Crypto.OpenPassword(cfg["secret"], d.Host);
            using (var f = new Form())
            {
                Theme.Form(f, t.Rtl, t["phoneTitle"], 460, 330);
                var col = Theme.Column(16);
                f.Controls.Add(col);
                col.Controls.Add(Theme.L(d.Name, 12, true, Theme.Text));
                col.Controls.Add(Theme.Wrap(t["phoneD"], 420, 9.5f, Theme.Muted));
                foreach (var pair in new[] { new[] { t["phoneAddr"], d.Ip }, new[] { t["phonePw"], pw } })
                {
                    col.Controls.Add(Theme.L(pair[0], 9, false, Theme.Muted));
                    var r = Theme.Row();
                    var v = new Label { Text = pair[1], AutoSize = true, Font = new Font("Consolas", 19f, FontStyle.Bold, GraphicsUnit.Pixel), ForeColor = Theme.Text, Margin = new Padding(0, 8, 12, 0), RightToLeft = RightToLeft.No };
                    string val = pair[1];
                    var cp = Theme.Btn(t["copy"], false);
                    cp.Click += delegate { Clipboard.SetText(val); };
                    r.Controls.Add(v); r.Controls.Add(cp);
                    col.Controls.Add(r);
                }
                if (!Cfg.Get(cfg, "allow", "").Split(',').Any(x => x.Length > 0))
                    col.Controls.Add(Theme.Wrap(t["phoneWarn"], 420, 9.5f, Theme.Danger));
                var close = Theme.Btn(t["close"], false);
                close.Click += delegate { f.Close(); };
                col.Controls.Add(close);
                f.ShowDialog(this);
            }
        }

        // One-time: let the PCs reach this laptop on the update port, from Tailscale addresses only.
        void AllowFirewall()
        {
            string rule = "name=\"Agent-bridge updates\"";
            try
            {
                var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c netsh advfirewall firewall delete rule " + rule + " >nul & netsh advfirewall firewall add rule " + rule +
                    " dir=in action=allow protocol=TCP localport=" + Paths.UpdatePort + " remoteip=100.64.0.0/10") { Verb = "runas", UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden });
                p.WaitForExit();
                if (p.ExitCode == 0) { cfg["fwUpd"] = "1"; Save(); }
            }
            catch { } // the admin prompt was declined
        }

        bool IsList { get { return Cfg.Get(cfg, "view", "grid") == "list"; } }
        void Save() { Store.Save(cfg); }

        // ---------- layout ----------

        void Build()
        {
            SuspendLayout();
            Controls.Clear(); pages.Clear(); nav.Clear();
            if (codeTimer != null) codeTimer.Stop();
            codeLbl = null; help = null; stAll = stOn = stConn = null;
            Theme.Form(this, t.Rtl, "Agent-bridge", 1180, 760);
            FormBorderStyle = FormBorderStyle.Sizable; MaximizeBox = true;
            MinimumSize = new Size(1000, 660);

            var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            pages["devices"] = DevicesPage(false);
            pages["favs"] = DevicesPage(true);
            pages["log"] = LogPage();
            pages["install"] = InstallPage();
            pages["settings"] = SettingsPage();
            foreach (var p in pages.Values) { p.Dock = DockStyle.Fill; p.Visible = false; content.Controls.Add(p); }

            // The sidebar is added last so it runs the full height, the top bar sits over the pages only.
            Controls.Add(content);
            Controls.Add(TopBar());
            Controls.Add(Sidebar());

            codeTimer = new Timer { Interval = 1000 };
            codeTimer.Tick += delegate { ShowCode(); };
            ResumeLayout();
            Show(page);
        }

        string U(string s) { return t.Rtl ? s : s.ToUpperInvariant(); }
        DockStyle Start { get { return t.Rtl ? DockStyle.Right : DockStyle.Left; } }
        DockStyle End { get { return t.Rtl ? DockStyle.Left : DockStyle.Right; } }

        Control TopBar()
        {
            var top = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Theme.Bg, Padding = new Padding(30, 22, 26, 12) };
            pageTitle = new Label { AutoSize = true, UseMnemonic = false, Font = Theme.F(11.5f, true), ForeColor = Theme.Text, BackColor = Color.Transparent, Dock = Start, Padding = new Padding(0, 7, 0, 0) };
            var tools = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = End, BackColor = Color.Transparent, Margin = Padding.Empty };
            var box = new Theme.RoundBox { Width = 260, Margin = new Padding(0, 2, 10, 0) };
            search = box.Box;
            search.GotFocus += delegate { box.Invalidate(); };
            search.LostFocus += delegate { box.Invalidate(); };
            Theme.Cue(search, t["search"]);
            search.TextChanged += delegate { if (page != "devices" && page != "favs") Show("devices"); Fill(); };
            search.KeyDown += (s, e) =>
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                var hit = Visible_(page == "favs");
                if (hit.Count >= 1) { sel = hit[0]; Fill(); Connect(false); }
            };
            var mode = Theme.Icon(Theme.Dark ? "" : "", Theme.Dark ? t["themeL"] : t["themeD"]);
            mode.Margin = new Padding(0, 2, 6, 0);
            mode.Click += delegate { ToggleTheme(); };
            var lang = Theme.Btn(t.Lang == "ar" ? "English" : "العربية", false);
            lang.MinimumSize = new Size(0, 32); lang.Margin = new Padding(0, 2, 0, 0);
            lang.Click += delegate { cfg["lang"] = t.Lang == "ar" ? "en" : "ar"; Save(); t = CText.Make(cfg["lang"]); Build(); Fill(); };
            tools.Controls.Add(box); tools.Controls.Add(mode); tools.Controls.Add(lang);
            top.Controls.Add(pageTitle); top.Controls.Add(tools);
            return top;
        }

        Control Sidebar()
        {
            var side = new SideCard(t.Rtl, t["yourAddr"], Cfg.Get(cfg, "adminip", ""), Cfg.Get(cfg, "company", "")) { Dock = DockStyle.Left, Width = 262 };
            int y = 112;
            foreach (var it in new[] {
                new[] { "devices", "", t["navDevices"] }, new[] { "favs", "", t["navFavs"] },
                new[] { "log", "", t["navLog"] }, new[] { "install", "", t["navInstall"] },
                new[] { "settings", "", t["navSettings"] } })
            {
                string key = it[0];
                var n = new NavItem(it[1], U(it[2]), t.Rtl) { Location = new Point(28, y), Size = new Size(262 - 56, 46) };
                n.Click += delegate { Show(key); };
                nav[key] = n; titles[key] = it[2];
                side.Controls.Add(n);
                y += 52;
            }
            return side;
        }

        void Show(string key)
        {
            page = key;
            foreach (var kv in pages) kv.Value.Visible = kv.Key == key;
            foreach (var kv in nav) { kv.Value.On = kv.Key == key; kv.Value.Invalidate(); }
            if (pageTitle != null) pageTitle.Text = U(titles[key]);
            if (key == "devices" || key == "favs") Fill();
            if (key == "log") FillLog();
            if (key == "install") FillInstall();
            if (key == "settings") FillSettings();
        }

        void ToggleTheme()
        {
            Theme.Dark = !Theme.Dark; cfg["theme"] = Theme.Dark ? "dark" : "light"; Save();
            Build(); Fill();
        }

        // Small grey line over a larger title, as on the template's cards.
        Control Head(string caption, string title, int width)
        {
            var h = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 8) };
            if (caption.Length > 0) { var c = Theme.Wrap(caption, width, 9, Theme.Muted); c.Margin = new Padding(0, 0, 0, 0); h.Controls.Add(c); }
            var tl = Theme.L(title, 14.5f, false, Theme.Text); tl.Margin = new Padding(0, 0, 0, 4);
            h.Controls.Add(tl);
            return h;
        }

        // ---------- devices / favorites ----------

        Panel DevicesPage(bool favs)
        {
            var pg = new Panel { BackColor = Theme.Bg, Padding = new Padding(26, 0, 26, 22) };

            var section = new Panel { Dock = DockStyle.Top, Height = 84, BackColor = Theme.Bg, Padding = new Padding(0, 8, 0, 8) };
            var head = Head(Cfg.Get(cfg, "company", ""), favs ? t["navFavs"] : t["devices"], 400); head.Dock = Start;
            section.Controls.Add(head);
            var views = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = End, BackColor = Color.Transparent, Padding = new Padding(0, 18, 0, 0) };
            var bG = ViewBtn("", t["viewGrid"]); bG.Click += delegate { SetView(false); };
            var bL = ViewBtn("", t["viewList"]); bL.Click += delegate { SetView(true); };
            var bR = Theme.Icon("", t["refresh"]); bR.Size = new Size(32, 30); bR.Margin = new Padding(8, 0, 0, 0); bR.Click += delegate { Reload(); };
            views.Controls.Add(bG); views.Controls.Add(bL); views.Controls.Add(bR);
            section.Controls.Add(views);

            var body = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            var g = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = Padding.Empty, BackColor = Theme.Bg };
            var card = new Theme.CardPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12) };
            var l = new Theme.RowList { Dock = DockStyle.Fill, Rtl = t.Rtl };
            l.RowClick += r => { sel = (Device)r.Tag; };
            l.RowDouble += r => { sel = (Device)r.Tag; Connect(false); };
            l.RowMenu += (r, pt) => { sel = (Device)r.Tag; DeviceMenu((Device)r.Tag).Show(l, pt); };
            var lh = new Theme.NoMirror { Dock = DockStyle.Fill, BackColor = Theme.Card, RightToLeft = RightToLeft.No }; lh.Controls.Add(l);
            card.Controls.Add(lh);
            Theme.DarkScroll(g); Theme.DarkScroll(l);
            body.Controls.Add(g); body.Controls.Add(card);
            g.Visible = !IsList; card.Visible = IsList;

            pg.Controls.Add(body);
            pg.Controls.Add(section);
            if (!favs) pg.Controls.Add(Stats());
            pg.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 18, BackColor = Theme.Bg });
            pg.Controls.Add(ActionBar());
            pg.Tag = new object[] { g, l, bG, bL, favs, card };
            PaintViewButtons(bG, bL);
            return pg;
        }

        // Three summary cards over the device list.
        Control Stats()
        {
            var row = new Panel { Dock = DockStyle.Top, Height = 128, BackColor = Theme.Bg, Padding = new Padding(0, 0, 0, 12) };
            stAll = new StatCard(t["statAll"], "", Theme.Accent, t.Rtl);
            stOn = new StatCard(t["statOnline"], "", Theme.Ok, t.Rtl);
            stConn = new StatCard(t["statConn"], "", Theme.Pink, t.Rtl);
            var cards = new[] { stAll, stOn, stConn };
            foreach (var c in cards) row.Controls.Add(c);
            EventHandler lay = (s, e) =>
            {
                int gap = 20, w = (row.ClientSize.Width - gap * 2) / 3, h = row.ClientSize.Height - row.Padding.Bottom;
                for (int i = 0; i < 3; i++)
                {
                    int x = i * (w + gap);
                    cards[i].Bounds = new Rectangle(t.Rtl ? row.ClientSize.Width - x - w : x, 0, w, h);
                }
            };
            row.Resize += lay; lay(row, EventArgs.Empty);
            return row;
        }

        void UpdateStats()
        {
            if (stAll == null) return;
            var vis = devs.Where(d => Cfg.Get(cfg, "hidden." + d.Host, "") != "1").ToList();
            int on = vis.Count(d => d.Online);
            stAll.Value = vis.Count.ToString(); stAll.Sub = string.Format(t["statFavs"], vis.Count(d => d.Fav));
            stOn.Value = on.ToString(); stOn.Ratio = vis.Count == 0 ? 0f : on / (float)vis.Count; stOn.Sub = string.Format(t["statOff"], vis.Count - on);
            var days = new int[7];
            try
            {
                if (File.Exists(LogFile))
                    foreach (var line in File.ReadAllLines(LogFile))
                    {
                        DateTime w;
                        if (!DateTime.TryParse(line.Split('\t')[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out w)) continue;
                        int ago = (DateTime.Today - w.ToLocalTime().Date).Days;
                        if (ago >= 0 && ago < 7) days[6 - ago]++;
                    }
            }
            catch { }
            stConn.Value = days.Sum().ToString(); stConn.Bars = days; stConn.Sub = t["stat7"];
            stAll.Invalidate(); stOn.Invalidate(); stConn.Invalidate();
        }

        Control ActionBar()
        {
            var bottom = new Theme.CardFlow { Dock = DockStyle.Bottom, Padding = new Padding(22, 16, 22, 12) };
            var row = Theme.Row();
            var bConnect = Theme.Btn(t["connect"], true); bConnect.Click += delegate { Connect(false); };
            var bCode = Theme.Btn(t["code"], false); bCode.Click += delegate { StartCode(); };
            var bConnectCode = Theme.Btn(t["connectCode"], false); bConnectCode.Click += delegate { Connect(true); };
            row.Controls.Add(bConnect); row.Controls.Add(bCode); row.Controls.Add(bConnectCode);
            var row2 = Theme.Row();
            var bRename = Theme.Btn(t["rename"], false); bRename.Click += delegate { var d = Selected(); if (d != null) Rename(d); };
            var bNote = Theme.Btn(t["noteEdit"], false); bNote.Click += delegate { var d = Selected(); if (d != null) EditNote(d); };
            var bFav = Theme.Btn(t["favToggle"], false); bFav.Click += delegate { var d = Selected(); if (d != null) ToggleFav(d); };
            var bHide = Theme.Btn(t["hide"], false); bHide.Click += delegate { var d = Selected(); if (d != null) Hide(d); };
            row2.Controls.Add(bRename); row2.Controls.Add(bNote); row2.Controls.Add(bFav); row2.Controls.Add(bHide);
            bottom.Controls.Add(row); bottom.Controls.Add(row2);
            var cl = Theme.L("", 14, true, Theme.Accent); cl.RightToLeft = RightToLeft.No;
            var hl = Theme.Wrap("", 820, 9, Theme.Muted);
            bottom.Controls.Add(cl); bottom.Controls.Add(hl);
            cl.Visible = hl.Visible = false; // shown only when they have something to say
            cl.TextChanged += delegate { cl.Visible = cl.Text.Length > 0; };
            hl.TextChanged += delegate { hl.Visible = hl.Text.Length > 0; };
            // both device pages share one code line and help line: the visible page's labels win
            bottom.VisibleChanged += delegate { if (bottom.Visible) { codeLbl = cl; help = hl; ShowCode(); } };
            if (codeLbl == null) { codeLbl = cl; help = hl; }
            return bottom;
        }

        // Grid / list: a two-button group, the active one filled.
        Button ViewBtn(string glyph, string text)
        {
            var b = Theme.Btn(text, false);
            b.Font = Theme.F(8.5f, false); b.MinimumSize = new Size(0, 30); b.Padding = new Padding(8, 0, 8, 0); b.Margin = new Padding(0, 0, 3, 0);
            return b;
        }

        void PaintViewButtons(Button g, Button l)
        {
            bool isList = IsList;
            foreach (var pair in new[] { new { b = g, on = !isList }, new { b = l, on = isList } })
            {
                pair.b.BackColor = pair.on ? Theme.Accent : Color.Transparent;
                pair.b.ForeColor = pair.on ? Color.White : Theme.Accent;
                pair.b.Invalidate();
            }
        }

        // Switch grid/list in place: no rebuild, like a folder view in Explorer.
        void SetView(bool asList)
        {
            if (IsList == asList) return;
            cfg["view"] = asList ? "list" : "grid"; Save();
            foreach (var key in new[] { "devices", "favs" })
            {
                var parts = (object[])pages[key].Tag;
                ((Control)parts[0]).Visible = !asList; ((Control)parts[5]).Visible = asList;
                PaintViewButtons((Button)parts[2], (Button)parts[3]);
            }
            Fill();
        }

        void Reload()
        {
            var all = Devices.Load();
            foreach (var d in all)
            {
                string a = Cfg.Get(cfg, "alias." + d.Host, "");
                d.Name = a.Length > 0 ? a : d.RawName;
                d.Note = Cfg.Get(cfg, "note." + d.Host, "");
                d.Fav = Cfg.Get(cfg, "fav." + d.Host, "") == "1";
                string v;
                if (UpdateServer.Seen.TryGetValue(d.Ip, out v) && v != Cfg.Get(cfg, "ver." + d.Host, "")) cfg["ver." + d.Host] = v;
                d.Ver = Cfg.Get(cfg, "ver." + d.Host, "");
            }
            devs = all;
            Save();
            if (sel != null) sel = devs.FirstOrDefault(d => d.Host == sel.Host);
            Fill();
        }

        List<Device> Visible_(bool favs)
        {
            string q = search == null ? "" : search.Text.Trim().ToLowerInvariant();
            return devs.Where(d => Cfg.Get(cfg, "hidden." + d.Host, "") != "1")
                .Where(d => !favs || d.Fav)
                .Where(d => q.Length == 0 || d.Name.ToLowerInvariant().Contains(q) || d.RawName.ToLowerInvariant().Contains(q) || d.Ip.Contains(q) || d.Note.ToLowerInvariant().Contains(q))
                .ToList();
        }

        void Fill()
        {
            if (page != "devices" && page != "favs") return;
            UpdateStats();
            var parts = (object[])pages[page].Tag;
            bool favs = (bool)parts[4];
            var show = Visible_(favs);
            string empty = devs.Count == 0 ? t["empty"] : favs && search.Text.Trim().Length == 0 ? t["noFavs"] : t["noMatch"];
            if (IsList) FillList((Theme.RowList)parts[1], show, empty);
            else FillGrid((FlowLayoutPanel)parts[0], show, empty);
        }

        void FillGrid(FlowLayoutPanel g, List<Device> show, string empty)
        {
            g.SuspendLayout();
            foreach (Control c in g.Controls) c.Dispose();
            g.Controls.Clear();
            foreach (var d in show)
            {
                var tile = new Tile(d, t, sel != null && sel.Host == d.Host) { Old = Outdated(d) };
                var dd = d;
                tile.MouseDown += (s, e) => { sel = dd; foreach (Control c in g.Controls) { var x = c as Tile; if (x != null) { x.Sel = x.Dev == dd; x.Invalidate(); } } };
                tile.DoubleClick += delegate { sel = dd; Connect(false); };
                tile.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right) DeviceMenu(dd).Show(tile, e.Location); };
                g.Controls.Add(tile);
            }
            if (show.Count == 0) g.Controls.Add(Theme.Wrap(empty, 600, 10.5f, Theme.Muted));
            g.ResumeLayout();
        }

        void FillList(Theme.RowList l, List<Device> show, string empty)
        {
            var rows = new List<Theme.ListRow>();
            int selIdx = -1;
            foreach (var d in show)
            {
                bool old = Outdated(d);
                rows.Add(new Theme.ListRow
                {
                    Title = (d.Fav ? "★  " : "") + d.Name,
                    Detail = d.Ip + (d.Note.Length > 0 ? "   ·   " + d.Note : ""),
                    Side = d.Online ? t["online"] : t["offline"] + "  ·  " + Seen(d),
                    SideColor = d.Online ? Theme.Ok : Theme.Muted,
                    Side2 = d.Ver.Length > 0 ? "v" + d.Ver : "", Side2Color = old ? Theme.Warn : Theme.Muted,
                    Glyph = "\uE7F4", Dot = d.Online ? Theme.Ok : Theme.Muted, Dim = !d.Online, Tag = d
                });
                if (sel != null && sel.Host == d.Host) selIdx = rows.Count - 1;
            }
            l.Empty = empty;
            l.SetRows(rows, selIdx);
            if (codeDev == null && help != null) help.Text = "";
        }

        bool Outdated(Device d) { return d.Ver.Length > 0 && publishedVer.Length > 0 && Updates.Newer(publishedVer, d.Ver); }

        string Seen(Device d)
        {
            if (d.Online) return t["now"];
            if (d.LastSeen == DateTime.MinValue) return "—";
            var ago = DateTime.UtcNow - d.LastSeen;
            if (ago.TotalMinutes < 60) return string.Format(t["agoM"], Math.Max(1, (int)ago.TotalMinutes));
            if (ago.TotalHours < 48) return string.Format(t["agoH"], (int)ago.TotalHours);
            return string.Format(t["agoD"], (int)ago.TotalDays);
        }

        ContextMenuStrip DeviceMenu(Device d)
        {
            var m = new ContextMenuStrip { RightToLeft = t.Rtl ? RightToLeft.Yes : RightToLeft.No, Font = Theme.F(10, false) };
            m.Items.Add(t["connect"], null, delegate { sel = d; Connect(false); });
            m.Items.Add(t["code"], null, delegate { sel = d; StartCode(); });
            m.Items.Add(t["connectCode"], null, delegate { sel = d; Connect(true); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(d.Fav ? t["favOff"] : t["favOn"], null, delegate { ToggleFav(d); });
            m.Items.Add(t["rename"], null, delegate { Rename(d); });
            m.Items.Add(t["noteEdit"], null, delegate { EditNote(d); });
            m.Items.Add(t["copyIp"], null, delegate { Clipboard.SetText(d.Ip); });
            m.Items.Add(t["phoneMenu"], null, delegate { PhoneInfo(d); });
            m.Items.Add(t["details"], null, delegate { Details(d); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(t["updNow"], null, delegate { SendCmd(d, "update"); });
            m.Items.Add(t["repair"], null, delegate { SendCmd(d, "repair"); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(t["hide"], null, delegate { Hide(d); });
            m.Items.Add(t["removeNet"], null, delegate { RemoveFromNetwork(d); });
            return m;
        }

        // ---------- device tools ----------

        // Commands ride on the PC's next update check (every two minutes).
        void SendCmd(Device d, string cmd)
        {
            UpdateServer.Requests[d.Ip] = cmd;
            MessageBox.Show(this, d.Online ? string.Format(t["cmdSent"], d.Name) : t["cmdOffline"], "Agent-bridge");
        }

        void ToggleFav(Device d)
        {
            if (d.Fav) cfg.Remove("fav." + d.Host); else cfg["fav." + d.Host] = "1";
            d.Fav = !d.Fav; Save(); Fill();
        }

        void Rename(Device d)
        {
            string v = Prompt(t["rename"], string.Format(t["renameD"], d.RawName), d.Name == d.RawName ? "" : d.Name);
            if (v == null) return;
            if (v.Length == 0) cfg.Remove("alias." + d.Host); else cfg["alias." + d.Host] = v;
            d.Name = v.Length == 0 ? d.RawName : v; Save(); Fill();
        }

        void EditNote(Device d)
        {
            string v = Prompt(t["noteEdit"], t["noteD"], d.Note);
            if (v == null) return;
            if (v.Length == 0) cfg.Remove("note." + d.Host); else cfg["note." + d.Host] = v;
            d.Note = v; Save(); Fill();
        }

        void Hide(Device d)
        {
            if (MessageBox.Show(this, string.Format(t["hideQ"], d.Name), "Agent-bridge", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            cfg["hidden." + d.Host] = "1"; Save();
            if (sel == d) sel = null;
            Fill();
        }

        void RemoveFromNetwork(Device d)
        {
            if (MessageBox.Show(this, string.Format(t["removeQ"], d.Name, d.RawName), "Agent-bridge", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            Process.Start("https://login.tailscale.com/admin/machines");
        }

        void Details(Device d)
        {
            string s = string.Format("{0}\r\n\r\n{1}: {2}\r\n{3}: {4}\r\n{5}: {6}\r\n{7}: {8}\r\n{9}: {10}\r\n{11}: {12}",
                d.Name, t["tsName"], d.RawName, t["ip"], d.Ip, t["state"], d.Online ? t["online"] : t["offline"],
                t["seen"], Seen(d), t["os"], d.Os, t["note"], d.Note.Length == 0 ? "—" : d.Note);
            MessageBox.Show(this, s, "Agent-bridge");
        }

        string Prompt(string title, string desc, string value)
        {
            using (var f = new Form())
            {
                Theme.Form(f, t.Rtl, title, 460, 200);
                var col = Theme.Column(16);
                f.Controls.Add(col);
                col.Controls.Add(Theme.Wrap(desc, 420, 10, Theme.Text));
                var box = Theme.Box(420); box.Text = value;
                col.Controls.Add(box);
                var ok = Theme.Btn(t["save"], true); ok.DialogResult = DialogResult.OK;
                col.Controls.Add(ok);
                f.AcceptButton = ok;
                if (f.ShowDialog(this) != DialogResult.OK) return null;
                return box.Text.Replace("\r", " ").Replace("\n", " ").Replace("=", "-").Trim();
            }
        }

        // ---------- log ----------

        Panel LogPage()
        {
            var pg = new Panel { BackColor = Theme.Bg, Padding = new Padding(26, 4, 26, 22) };
            var card = new Theme.CardPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 18, 18, 14) };
            logList = new Theme.RowList { Dock = DockStyle.Fill, Rtl = t.Rtl, Empty = t["logEmpty"] };
            Theme.DarkScroll(logList);
            var lh = new Theme.NoMirror { Dock = DockStyle.Fill, BackColor = Theme.Card, RightToLeft = RightToLeft.No }; lh.Controls.Add(logList);
            var head = Head(t["logD"], t["navLog"], 700); head.Dock = DockStyle.Top;
            var gap = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Theme.Card };
            card.Controls.Add(lh);
            card.Controls.Add(gap);
            card.Controls.Add(head);
            pg.Controls.Add(card);
            return pg;
        }

        void FillLog()
        {
            var rows = new List<Theme.ListRow>();
            if (File.Exists(LogFile))
                foreach (var line in File.ReadAllLines(LogFile).Reverse().Take(500))
                {
                    var p = line.Split('\t');
                    if (p.Length < 3) continue;
                    DateTime w;
                    string when = DateTime.TryParse(p[0], null, System.Globalization.DateTimeStyles.RoundtripKind, out w) ? w.ToLocalTime().ToString("yyyy-MM-dd   HH:mm") : p[0];
                    bool code = p[2] == "code";
                    rows.Add(new Theme.ListRow { Title = p[1], Detail = code ? t["code"] : t["connect"], Side = when, Glyph = code ? "\uE72E" : "\uE7F4" });
                }
            logList.SetRows(rows, -1);
        }

        void LogConnect(Device d, bool code)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
                File.AppendAllText(LogFile, DateTime.UtcNow.ToString("o") + "\t" + d.Name.Replace("\t", " ") + "\t" + (code ? "code" : "open") + "\r\n");
            }
            catch { }
        }

        // Cards of a fixed width that wrap like the template's grid.
        FlowLayoutPanel CardGrid()
        {
            var f = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg, Padding = new Padding(26, 4, 26, 22) };
            Theme.DarkScroll(f);
            return f;
        }

        Theme.CardFlow NewCard(string caption, string title)
        {
            var c = new Theme.CardFlow { MinimumSize = new Size(400, 0), MaximumSize = new Size(400, 0), Margin = new Padding(0, 0, 20, 20) };
            c.Controls.Add(Head(caption, title, 356));
            return c;
        }

        // ---------- install & key ----------

        Panel InstallPage()
        {
            var pg = new Panel { BackColor = Theme.Bg };
            var grid = CardGrid();
            var c1 = NewCard(t["installD"], t["navInstall"]);
            var b = Theme.Btn(t["package"], true); b.Click += delegate { BuildPackage(false); };
            c1.Controls.Add(b);
            var c7 = NewCard(t["package7D"], t["package7"]);
            var b7 = Theme.Btn(t["package7"], false); b7.Click += delegate { BuildPackage(true); };
            c7.Controls.Add(b7);
            var c2 = NewCard("", t["keyTitle"]);
            keyAge = Theme.Wrap("", 356, 9.5f, Theme.Muted);
            c2.Controls.Add(keyAge);
            var k = Theme.Btn(t["newKey"], false); k.Click += delegate { UpdateKey(); FillInstall(); };
            c2.Controls.Add(k);
            var cu = NewCard(t["updD"], t["updTitle"]);
            updState = Theme.Wrap("", 356, 9.5f, Theme.Muted);
            cu.Controls.Add(updState);
            var fw = Theme.Btn(t["updFw"], false); fw.Click += delegate { AllowFirewall(); FillInstall(); };
            cu.Controls.Add(fw);
            var all = Theme.Btn(t["updAll"], false);
            all.Click += delegate
            {
                int n = 0;
                foreach (var d in devs.Where(x => x.Online)) { UpdateServer.Requests[d.Ip] = "update"; n++; }
                MessageBox.Show(this, string.Format(t["cmdSentAll"], n), "Agent-bridge");
            };
            cu.Controls.Add(all);
            cu.Tag = fw;
            updCard = cu;
            grid.Controls.Add(c1); grid.Controls.Add(cu); grid.Controls.Add(c2); grid.Controls.Add(c7);
            pg.Controls.Add(grid);
            return pg;
        }

        void FillInstall()
        {
            DateTime kd;
            if (DateTime.TryParse(Cfg.Get(cfg, "keydate", ""), out kd))
            {
                int age = (int)(DateTime.UtcNow - kd).TotalDays;
                keyAge.Text = string.Format(t["keyAge"], age, Math.Max(0, 90 - age));
                keyAge.ForeColor = age >= 80 ? Theme.Warn : Theme.Muted;
            }
            else keyAge.Text = t["keyUnknown"];
            int known = devs.Count(d => d.Ver.Length > 0), fresh = devs.Count(d => d.Ver.Length > 0 && !Outdated(d));
            string st = publishedVer.Length == 0 ? t["updNone"] : string.Format(t["updVer"], publishedVer, fresh, known);
            st += "\r\n" + (UpdateServer.Listening ? t["updOn"] : t["updOff"] + (UpdateServer.Problem.Length > 0 ? " (" + UpdateServer.Problem + ")" : ""));
            updState.Text = st;
            updState.ForeColor = UpdateServer.Listening ? Theme.Muted : Theme.Warn;
            ((Control)updCard.Tag).Visible = Cfg.Get(cfg, "fwUpd", "") != "1";
        }

        // ---------- settings ----------

        Panel SettingsPage()
        {
            var pg = new Panel { BackColor = Theme.Bg };
            var grid = CardGrid();

            var c1 = NewCard("", t["look"]);
            var r1 = Theme.Row();
            var lang = Theme.Btn(t.Lang == "ar" ? "English" : "العربية", false);
            lang.Click += delegate { cfg["lang"] = t.Lang == "ar" ? "en" : "ar"; Save(); t = CText.Make(cfg["lang"]); Build(); Fill(); };
            var theme = Theme.Btn(Theme.Dark ? t["themeL"] : t["themeD"], false);
            theme.Click += delegate { ToggleTheme(); };
            r1.Controls.Add(lang); r1.Controls.Add(theme);
            c1.Controls.Add(r1);

            var c2 = NewCard(t["orgD"], t["org"]);
            var r2 = Theme.Row();
            var bCo = Theme.Btn(t["editCompany"], false);
            bCo.Click += delegate { var v = Prompt(t["editCompany"], t["company"], Cfg.Get(cfg, "company", "")); if (!string.IsNullOrEmpty(v)) { cfg["company"] = v; Save(); Build(); } };
            var bAd = Theme.Btn(t["editAdmin"], false);
            bAd.Click += delegate { var v = Prompt(t["editAdmin"], t["admin"], Cfg.Get(cfg, "admin", "IT")); if (!string.IsNullOrEmpty(v)) { cfg["admin"] = v; Save(); } };
            r2.Controls.Add(bCo); r2.Controls.Add(bAd);
            c2.Controls.Add(r2);
            var modeNow = Theme.Wrap("", 356, 9.5f, Theme.Muted);
            c2.Controls.Add(modeNow);
            var bMode = Theme.Btn(t["defModeBtn"], false);
            bMode.Click += delegate { cfg["defaultMode"] = Cfg.Get(cfg, "defaultMode", "code") == "open" ? "code" : "open"; Save(); FillSettings(); };
            c2.Controls.Add(bMode);

            var c3 = NewCard("", t["hiddenTitle"]);
            hiddenLbl = Theme.Wrap("", 356, 9.5f, Theme.Muted);
            c3.Controls.Add(hiddenLbl);
            var bUnhide = Theme.Btn(t["unhide"], false);
            bUnhide.Click += delegate { foreach (var k in cfg.Keys.Where(x => x.StartsWith("hidden.")).ToList()) cfg.Remove(k); Save(); FillSettings(); };
            c3.Controls.Add(bUnhide);

            var c4 = NewCard("", t["checks"]);
            tsState = Theme.L("", 10, false, Theme.Text); rdState = Theme.L("", 10, false, Theme.Text);
            c4.Controls.Add(tsState); c4.Controls.Add(rdState);

            var c5 = NewCard(t["allowCardD"], t["allowCard"]);
            allowLbl = Theme.Wrap("", 356, 9.5f, Theme.Muted);
            c5.Controls.Add(allowLbl);
            var bAllow = Theme.Btn(t["allowBtn"], false);
            bAllow.Click += delegate { ManageAllowed(); };
            c5.Controls.Add(bAllow);

            grid.Controls.Add(c1); grid.Controls.Add(c2); grid.Controls.Add(c5); grid.Controls.Add(c3); grid.Controls.Add(c4);
            pg.Controls.Add(grid);
            pg.Tag = modeNow;
            return pg;
        }

        void FillSettings()
        {
            int hidden = cfg.Keys.Count(k => k.StartsWith("hidden."));
            hiddenLbl.Text = string.Format(t["hiddenN"], hidden);
            var names = Cfg.Get(cfg, "allowNames", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Replace("=", "  ·  ")).ToList();
            allowLbl.Text = names.Count == 0 ? t["allowNoneSet"] : string.Format(t["allowN"], names.Count) + "\r\n" + string.Join("\r\n", names);
            ((Label)pages["settings"].Tag).Text = string.Format(t["defModeNow"], Cfg.Get(cfg, "defaultMode", "code") == "open" ? t["defOpen"] : t["defCode"]);
            bool ts = File.Exists(Paths.Tailscale), rd = File.Exists(Paths.RustDesk);
            tsState.Text = "Tailscale  ·  " + (ts ? t["swOk"] : t["swMissing"]); tsState.ForeColor = ts ? Theme.Ok : Theme.Danger;
            rdState.Text = "RustDesk  ·  " + (rd ? t["swOk"] : t["swMissing"]); rdState.ForeColor = rd ? Theme.Ok : Theme.Danger;
        }

        // ---------- session ----------

        Device Selected()
        {
            if (sel == null) { MessageBox.Show(this, t["pick"], "Agent-bridge"); return null; }
            return sel;
        }

        void StartCode()
        {
            var d = Selected();
            if (d == null) return;
            if (codeDev == null || codeDev.Host != d.Host) frozenCode = null;
            codeDev = d;
            help.Text = t["codeHelp"];
            ShowCode();
            codeTimer.Start();
        }

        // The shown code stays fixed while the device still accepts it (its minute and the next one).
        string frozenCode;
        long frozenStep;

        void ShowCode()
        {
            if (codeDev == null || codeLbl == null) return;
            var now = DateTime.UtcNow;
            long step = Crypto.Step(now);
            if (frozenCode == null || step > frozenStep + 1)
            {
                frozenStep = step;
                frozenCode = Crypto.Code(cfg["secret"], codeDev.Host, step);
            }
            int left = Crypto.SecondsLeftInStep(now) + (step == frozenStep ? 60 : 0);
            codeLbl.Text = string.Format(t["codeFor"], codeDev.Name, frozenCode.Substring(0, 3) + " " + frozenCode.Substring(3), left);
            help.Text = t["codeHelp"];
        }

        void Connect(bool withCode)
        {
            var d = Selected();
            if (d == null) return;
            if (!File.Exists(Paths.RustDesk)) { MessageBox.Show(this, t["noRd"], "Agent-bridge"); return; }
            string pw;
            if (withCode)
            {
                if (codeDev == null || codeDev.Host != d.Host || frozenCode == null) { StartCode(); return; }
                pw = Crypto.CodePassword(cfg["secret"], d.Host, frozenCode);
            }
            else pw = Crypto.OpenPassword(cfg["secret"], d.Host);
            LogConnect(d, withCode);
            Process.Start(new ProcessStartInfo(Paths.RustDesk, "--connect " + d.Ip + " --password " + pw) { UseShellExecute = false });
        }

        void UpdateKey()
        {
            using (var f = new Form())
            {
                Theme.Form(f, t.Rtl, t["newKey"], 480, 230);
                var col = Theme.Column(16);
                f.Controls.Add(col);
                col.Controls.Add(Theme.Wrap(t["newKeyD"], 440, 10, Theme.Text));
                var box = Theme.Box(440);
                box.UseSystemPasswordChar = true; box.RightToLeft = RightToLeft.No;
                col.Controls.Add(box);
                var ok = Theme.Btn(t["save"], true);
                ok.DialogResult = DialogResult.OK;
                col.Controls.Add(ok);
                f.AcceptButton = ok;
                if (f.ShowDialog(this) != DialogResult.OK) return;
                string k = box.Text.Trim();
                if (!k.StartsWith("tskey-")) { MessageBox.Show(this, t["need"], "Agent-bridge"); return; }
                cfg["authkey"] = k;
                cfg["keydate"] = DateTime.UtcNow.ToString("yyyy-MM-dd");
                Store.Save(cfg);
                MessageBox.Show(this, t["keySaved"], "Agent-bridge");
            }
        }

        void BuildPackage(bool win7)
        {
            DateTime kd;
            if (DateTime.TryParse(Cfg.Get(cfg, "keydate", ""), out kd))
            {
                int age = (int)(DateTime.UtcNow - kd).TotalDays;
                if (age >= 88 && MessageBox.Show(this, string.Format(t["keyOld"], age), "Agent-bridge", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            }
            string self = Path.GetDirectoryName(Application.ExecutablePath);
            string hostVer;
            byte[] hostBin = HostBin(out hostVer);
            if (hostBin == null) { MessageBox.Show(this, t["updNone"], "Agent-bridge"); return; }
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string dir = Path.Combine(Path.GetTempPath(), "AgentBridge-Host-" + Guid.NewGuid().ToString("N").Substring(0, 6));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "AgentBridgeHost.exe"), hostBin);
            // the official installers ride along, so the PC needs no store and no download
            string src = Path.Combine(self, "installers"), dst = Path.Combine(dir, "installers");
            Directory.CreateDirectory(dst);
            var missing = new List<string>();
            foreach (var name in win7 ? Installers.Win7 : Installers.Normal)
            {
                string f = Path.Combine(src, name);
                if (Installers.Ok(f)) File.Copy(f, Path.Combine(dst, name)); else missing.Add(name);
            }
            if (missing.Count > 0 && MessageBox.Show(this, string.Format(t["pkgMissing"], string.Join("\r\n", missing)), "Agent-bridge", MessageBoxButtons.YesNo) != DialogResult.Yes)
            { Directory.Delete(dir, true); return; }
            var org = new Dictionary<string, string>();
            foreach (var k in new[] { "company", "admin", "authkey", "secret", "adminip", "lang", "defaultMode", "signpub" }) org[k] = Cfg.Get(cfg, k, "");
            Cfg.Save(Path.Combine(dir, "org.cfg"), org);
            File.WriteAllText(Path.Combine(dir, "اقرأني - README.txt"),
                "Agent-bridge\r\n\r\n" +
                "خطوات التثبيت\r\n1) فك ضغط الملف في أي مجلد\r\n2) شغّل AgentBridgeHost.exe ووافق على طلب صلاحيات المسؤول\r\n3) اختر طريقة الوصول، ووافق على الشروط، ثم اضغط «تثبيت»\r\n\r\n" +
                "Installation steps\r\n1) Extract the file to any folder\r\n2) Run AgentBridgeHost.exe and accept the administrator prompt\r\n3) Choose the access method, accept the terms, then press Install\r\n", new UTF8Encoding(true));
            string zip = Path.Combine(desk, "AgentBridge-Host-" + Safe(Cfg.Get(cfg, "company", "org")) + (win7 ? "-Win7" : "") + ".zip");
            if (File.Exists(zip)) File.Delete(zip);
            Cursor = Cursors.WaitCursor;
            try { ZipFile.CreateFromDirectory(dir, zip, System.IO.Compression.CompressionLevel.Fastest, false); }
            finally { Cursor = Cursors.Default; }
            Directory.Delete(dir, true);
            MessageBox.Show(this, string.Format(t["pkgDone"], zip), "Agent-bridge");
        }

        static string Safe(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            return s.Replace(' ', '-');
        }
    }

    // A device card in the dashboard style: grey caption, icon and name, status, address.
    class Tile : Control
    {
        static string ShortVer(string v) { var p = v.Split('.'); return p.Length == 4 ? p[1] + "." + p[2] + "." + p[3] : v; }

        public Device Dev;
        public bool Sel, Old;
        bool hover;
        readonly Tr t;
        static readonly Color[] Pal = {
            Color.FromArgb(0x1D, 0x8C, 0xF8), Color.FromArgb(0xE1, 0x4E, 0xCA), Color.FromArgb(0x00, 0xD6, 0xAE),
            Color.FromArgb(0xFF, 0x8D, 0x72), Color.FromArgb(0xBA, 0x54, 0xF5), Color.FromArgb(0xFD, 0x5D, 0x93), Color.FromArgb(0x33, 0x58, 0xF4) };

        public Tile(Device d, Tr t, bool sel)
        {
            Dev = d; this.t = t; Sel = sel;
            Size = new Size(236, 132); Margin = new Padding(0, 0, 18, 18);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        Color Hue()
        {
            int h = 0; foreach (char ch in Dev.Host) h = (h * 31 + ch) & 0x7fffffff;
            return Dev.Online ? Pal[h % Pal.Length] : Theme.Muted;
        }

        Rectangle M(int x, int y, int w, int h) { return t.Rtl ? new Rectangle(Width - x - w, y, w, h) : new Rectangle(x, y, w, h); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            bool rtl = t.Rtl;
            var al = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            using (var path = Theme.Round(r, 4))
            {
                using (var w = new SolidBrush(hover ? Theme.Mix(Theme.Card, Theme.Text, Theme.Dark ? 0.04f : 0.025f) : Theme.Card)) g.FillPath(w, path);
                var c = Hue();
                string os = Dev.Os.Length > 0 ? char.ToUpperInvariant(Dev.Os[0]) + Dev.Os.Substring(1) : "—";
                string cap = os + (Dev.Ver.Length > 0 ? "  ·  v" + ShortVer(Dev.Ver) : ""); // the year is left out so the version fits the card
                TextRenderer.DrawText(g, cap, Theme.F(8.5f, false), M(20, 14, Width - 70, 20), Old ? Theme.Warn : Theme.Muted, al);
                if (Dev.Fav) TextRenderer.DrawText(g, "★", Theme.F(11, false), M(Width - 38, 10, 24, 24), Color.FromArgb(0xFF, 0xC8, 0x4A), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, "\uE7F4", Theme.Px("Segoe MDL2 Assets", 14f), M(16, 38, 30, 34), c, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(g, Dev.Name, Theme.F(12.5f, false), M(52, 36, Width - 68, 36), Theme.Text, al);
                var stC = Dev.Online ? Theme.Ok : Theme.Muted;
                var dot = M(22, 85, 8, 8);
                using (var b = new SolidBrush(stC)) g.FillEllipse(b, dot);
                TextRenderer.DrawText(g, Dev.Online ? t["online"] : t["offline"], Theme.F(9, false), M(38, 77, Width - 56, 24), stC, al);
                TextRenderer.DrawText(g, Dev.Ip + (Dev.Note.Length > 0 ? "  ·  " + Dev.Note : ""), Theme.F(8.5f, false), M(20, 100, Width - 40, 22), Theme.Muted, al);
                if (Sel) using (var pen = new Pen(Theme.Accent, 1.6f)) g.DrawPath(pen, path);
            }
        }
    }

    // Summary card: caption, icon and number, a small chart on the other side.
    class StatCard : Control
    {
        public string Value = "0", Sub = "";
        public float Ratio = -1;
        public int[] Bars;
        readonly string caption, glyph;
        readonly Color hue;
        readonly bool rtl;

        public StatCard(string caption, string glyph, Color hue, bool rtl)
        {
            this.caption = caption; this.glyph = glyph; this.hue = hue; this.rtl = rtl;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        Rectangle M(int x, int y, int w, int h) { return rtl ? new Rectangle(Width - x - w, y, w, h) : new Rectangle(x, y, w, h); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), 4))
            using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, path);
            var al = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            int half = Width / 2;
            TextRenderer.DrawText(g, caption, Theme.F(9, false), M(20, 14, half, 22), Theme.Muted, al);
            TextRenderer.DrawText(g, glyph, Theme.Px("Segoe MDL2 Assets", 13f), M(18, 42, 28, 34), hue, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Value, Theme.F(17, false), M(50, 36, half - 30, 42), Theme.Text, al);
            TextRenderer.DrawText(g, Sub, Theme.F(8.5f, false), M(20, 80, half, 20), Theme.Muted, al);

            // chart area on the other side
            var area = M(Width - 20 - Math.Min(170, half - 30), 20, Math.Min(170, half - 30), Height - 40);
            if (Ratio >= 0)
            {
                int d = Math.Min(area.Height, 66);
                var ring = new Rectangle(rtl ? area.X + 6 : area.Right - d - 6, area.Y + (area.Height - d) / 2, d, d);
                using (var track = new Pen(Theme.Line, 7)) g.DrawEllipse(track, ring);
                using (var arc = new Pen(hue, 7) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    if (Ratio > 0) g.DrawArc(arc, ring, -90, Math.Max(2f, 360f * Ratio));
                TextRenderer.DrawText(g, ((int)Math.Round(Ratio * 100)) + "%", Theme.F(8.5f, true), ring, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            else if (Bars != null && Bars.Length > 0)
            {
                int max = Math.Max(1, Bars.Max());
                int n = Bars.Length, gap = 7, bw = Math.Max(6, (area.Width - gap * (n - 1)) / n);
                int baseY = area.Bottom;
                using (var axis = new Pen(Theme.Line)) g.DrawLine(axis, area.X, baseY, area.Right, baseY);
                using (var pen = new Pen(hue, 1.6f))
                using (var fill = new SolidBrush(Color.FromArgb(40, hue)))
                    for (int i = 0; i < n; i++)
                    {
                        int idx = rtl ? n - 1 - i : i;
                        int h = Math.Max(3, (int)((area.Height - 6) * Bars[idx] / (float)max));
                        var br = new Rectangle(area.X + i * (bw + gap), baseY - h, bw, h);
                        g.FillRectangle(fill, br); g.DrawRectangle(pen, br);
                    }
            }
            else
            {
                // a soft line under the number, in the card's color
                var bar = M(20, Height - 12, Math.Min(Width - 40, Width / 2 - 20), 3);
                using (var tr = new SolidBrush(Theme.Line)) g.FillRectangle(tr, bar);
                using (var b2 = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(bar.X, bar.Y, bar.Width + 1, bar.Height), Theme.Accent, Theme.Accent2, 0f)) g.FillRectangle(b2, bar);
            }
        }
    }

    // The blue sidebar card: logo on top, pages in the middle, your address at the bottom.
    class SideCard : Panel
    {
        readonly bool rtl;
        readonly string addrTitle, ip, company;
        public SideCard(bool rtl, string addrTitle, string ip, string company)
        {
            this.rtl = rtl; this.addrTitle = addrTitle; this.ip = ip; this.company = company;
            DoubleBuffered = true; ResizeRedraw = true; BackColor = Theme.Bg;
        }

        Rectangle CardRect { get { return new Rectangle(rtl ? 0 : 16, 16, Width - 16, Height - 32); } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Bg);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = CardRect;
            using (var path = Theme.Round(r, 4))
            using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Theme.Accent, Theme.Accent2, 90f))
                g.FillPath(br, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = CardRect;
            var al = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            // logo
            var circle = new Rectangle(rtl ? r.Right - 22 - 38 : r.X + 22, r.Y + 22, 38, 38);
            using (var b = new SolidBrush(Color.FromArgb(70, 10, 20, 60))) g.FillEllipse(b, circle);
            TextRenderer.DrawText(g, "\uE77B", Theme.Px("Segoe MDL2 Assets", 13f), circle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            var nameR = rtl ? new Rectangle(r.X + 16, r.Y + 22, r.Width - 92, 38) : new Rectangle(r.X + 72, r.Y + 22, r.Width - 88, 38);
            TextRenderer.DrawText(g, "AGENT-BRIDGE", Theme.F(9.5f, true), nameR, Color.White, (al & ~(TextFormatFlags.Right | TextFormatFlags.RightToLeft)) | (rtl ? TextFormatFlags.Right : 0));
            using (var p = new Pen(Color.FromArgb(110, Color.White))) g.DrawLine(p, r.X + 18, r.Y + 78, r.Right - 18, r.Y + 78);
            // your address
            int fy = r.Bottom - 118;
            using (var p = new Pen(Color.FromArgb(110, Color.White))) g.DrawLine(p, r.X + 18, fy, r.Right - 18, fy);
            var tx = new Rectangle(r.X + 24, 0, r.Width - 48, 0);
            TextRenderer.DrawText(g, addrTitle, Theme.F(9, false), new Rectangle(tx.X, fy + 12, tx.Width, 24), Color.FromArgb(220, 255, 255, 255), al);
            TextRenderer.DrawText(g, ip, Theme.F(14, true), new Rectangle(tx.X, fy + 38, tx.Width, 34), Color.White, (al & ~(TextFormatFlags.Right | TextFormatFlags.RightToLeft)) | (rtl ? TextFormatFlags.Right : 0));
            TextRenderer.DrawText(g, company, Theme.F(9, false), new Rectangle(tx.X, fy + 74, tx.Width, 26), Color.FromArgb(220, 255, 255, 255), al);
        }
    }

    // Sidebar item over the blue card: line icon + label, a soft white pill when its page is open.
    class NavItem : Control
    {
        public bool On;
        bool hover;
        readonly string glyph, text;
        readonly bool rtl;

        public NavItem(string glyph, string text, bool rtl)
        {
            this.glyph = glyph; this.text = text; this.rtl = rtl;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (On || hover)
                using (var path = Theme.Round(r, 3))
                using (var b = new SolidBrush(Color.FromArgb(On ? 48 : 22, 255, 255, 255)))
                    g.FillPath(b, path);
            var fg = On ? Color.White : Color.FromArgb(225, 255, 255, 255);
            var icon = new Rectangle(rtl ? Width - 46 : 8, 0, 36, Height);
            TextRenderer.DrawText(g, glyph, Theme.Px("Segoe MDL2 Assets", 13f), icon, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            var tr = rtl ? new Rectangle(8, 0, Width - 62, Height) : new Rectangle(54, 0, Width - 62, Height);
            TextRenderer.DrawText(g, text, Theme.F(rtl ? 10 : 9, On), tr, fg,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left));
        }
    }

    // Serves the signed host app to the PCs: GET /manifest (version, sha256, size, signature) and GET /host.exe.
    // Listens on this laptop's Tailscale address only, and notes which version each PC reports.
    static class UpdateServer
    {
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Seen = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        // one pending command per PC address ("update" or "repair"), handed out with its next manifest
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Requests = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        public static volatile bool Listening;
        // "allow|<addresses>|<signature>", sent as line 6 of every manifest
        public static volatile string Allow = "";
        public static string Problem = "";
        static byte[] exe, manifest;
        static readonly object gate = new object();
        static Thread loop;

        public static void Publish(byte[] data, string man) { lock (gate) { exe = data; manifest = Encoding.UTF8.GetBytes(man); } }

        public static void Start(string ip)
        {
            IPAddress addr;
            if (loop != null || !IPAddress.TryParse(ip, out addr)) return;
            loop = new Thread(() => Run(addr)) { IsBackground = true };
            loop.Start();
        }

        static void Run(IPAddress addr)
        {
            while (true)
            {
                TcpListener l = null;
                try
                {
                    l = new TcpListener(addr, Paths.UpdatePort);
                    l.Start(); Listening = true; Problem = "";
                    while (true) { var c = l.AcceptTcpClient(); ThreadPool.QueueUserWorkItem(Serve, c); }
                }
                catch (Exception e) { Listening = false; Problem = e.Message; }
                finally { if (l != null) try { l.Stop(); } catch { } }
                Thread.Sleep(30000); // Tailscale may come up later
            }
        }

        static string Line(Stream s)
        {
            var b = new List<byte>();
            while (b.Count < 2048)
            {
                int c = s.ReadByte();
                if (c < 0) return b.Count == 0 ? null : Encoding.ASCII.GetString(b.ToArray());
                if (c == '\n') break;
                if (c != '\r') b.Add((byte)c);
            }
            return Encoding.ASCII.GetString(b.ToArray());
        }

        static void Serve(object o)
        {
            using (var c = (TcpClient)o)
            {
                try
                {
                    c.ReceiveTimeout = 10000; c.SendTimeout = 120000;
                    var s = c.GetStream();
                    string req = Line(s) ?? "";
                    for (int i = 0; i < 50; i++) { var h = Line(s); if (string.IsNullOrEmpty(h)) break; }
                    var parts = req.Split(' ');
                    string path = parts.Length > 1 ? parts[1] : "";
                    string ip = ((IPEndPoint)c.Client.RemoteEndPoint).Address.ToString();
                    byte[] body = null;
                    lock (gate)
                    {
                        if (path.StartsWith("/manifest"))
                        {
                            int q = path.IndexOf("?v=");
                            if (q > 0)
                            {
                                string v = new string(path.Substring(q + 3).TakeWhile(ch => char.IsDigit(ch) || ch == '.').Take(24).ToArray());
                                if (v.Length > 0) Seen[ip] = v;
                            }
                            string cmd;
                            if (manifest == null || !Requests.TryRemove(ip, out cmd)) cmd = "";
                            body = manifest == null ? null : manifest.Concat(Encoding.ASCII.GetBytes("\n" + cmd + "\n" + Allow)).ToArray();
                        }
                        else if (path == "/host.exe") body = exe;
                    }
                    string head = body == null ? "HTTP/1.0 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                        : "HTTP/1.0 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
                    var hb = Encoding.ASCII.GetBytes(head);
                    s.Write(hb, 0, hb.Length);
                    if (body != null) s.Write(body, 0, body.Length);
                }
                catch { }
            }
        }
    }
}
