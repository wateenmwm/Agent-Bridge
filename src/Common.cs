// Agent-bridge — shared code (controller + host). C# 5 / .NET Framework 4.8 (built into Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace AgentBridge
{
    public static class Crypto
    {
        public static string NewSecret()
        {
            var b = new byte[32];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            return Convert.ToBase64String(b);
        }

        public static string RandomPassword()
        {
            var b = new byte[24];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            return "x-" + B32(b, 30);
        }

        static byte[] H(string secret, string msg)
        {
            using (var h = new HMACSHA256(Convert.FromBase64String(secret)))
                return h.ComputeHash(Encoding.UTF8.GetBytes(msg));
        }

        public static string Norm(string host)
        {
            host = (host ?? "").Trim().ToLowerInvariant();
            int dot = host.IndexOf('.');
            return dot > 0 ? host.Substring(0, dot) : host;
        }

        // Password RustDesk uses on a device in "always open" mode.
        public static string OpenPassword(string secret, string host)
        {
            return "ab-" + B32(H(secret, "open|" + Norm(host)), 20);
        }

        // Password RustDesk uses for one minute after the employee typed a valid code.
        public static string CodePassword(string secret, string host, string code)
        {
            return "ab-" + B32(H(secret, "code|" + Norm(host) + "|" + code), 20);
        }

        public static long Step(DateTime utc)
        {
            return (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds / 60;
        }

        public static int SecondsLeftInStep(DateTime utc)
        {
            long s = (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            return 60 - (int)(s % 60);
        }

        // 6-digit session code for a device and a one-minute time step (TOTP-like).
        public static string Code(string secret, string host, long step)
        {
            var h = H(secret, "totp|" + Norm(host) + "|" + step);
            int o = h[h.Length - 1] & 0xf;
            int v = ((h[o] & 0x7f) << 24) | (h[o + 1] << 16) | (h[o + 2] << 8) | h[o + 3];
            return (v % 1000000).ToString("D6");
        }

        // Accepts the code of the current minute or the previous one.
        public static bool VerifyCode(string secret, string host, string code)
        {
            if (code == null || code.Length != 6) return false;
            long now = Step(DateTime.UtcNow);
            bool ok = false;
            for (long s = now - 1; s <= now; s++) ok |= SlowEquals(Code(secret, host, s), code);
            return ok;
        }

        static bool SlowEquals(string a, string b)
        {
            if (a.Length != b.Length) return false;
            int d = 0;
            for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i];
            return d == 0;
        }

        static string B32(byte[] data, int len)
        {
            const string abc = "abcdefghjkmnpqrstuvwxyz23456789";
            var sb = new StringBuilder();
            for (int i = 0; i < data.Length && sb.Length < len; i++) sb.Append(abc[data[i] % abc.Length]);
            return sb.ToString();
        }
    }

    // Simple key=value file.
    public static class Cfg
    {
        public static Dictionary<string, string> Parse(string text)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim('\r', ' ', '﻿');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
            return d;
        }

        public static Dictionary<string, string> Load(string path)
        {
            return Parse(File.ReadAllText(path, Encoding.UTF8));
        }

        public static string Format(Dictionary<string, string> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d) sb.Append(kv.Key).Append('=').Append((kv.Value ?? "").Replace("\r", " ").Replace("\n", " ")).Append("\r\n");
            return sb.ToString();
        }

        public static void Save(string path, Dictionary<string, string> d)
        {
            File.WriteAllText(path, Format(d), new UTF8Encoding(false));
        }

        public static string Get(Dictionary<string, string> d, string k, string def)
        {
            string v;
            return d.TryGetValue(k, out v) && v != null ? v : def;
        }
    }

    public static class Run
    {
        // Runs a program hidden and returns exit code; output goes to the log callback.
        // Runs a command and returns what it printed.
        public static string Out(string file, string args, int timeoutMs)
        {
            var sb = new StringBuilder();
            int r = Exec(file, args, s => sb.AppendLine(s.Trim()), timeoutMs);
            return (r == -1 ? "timeout " : "") + sb.ToString().Trim();
        }

        public static int Exec(string file, string args, Action<string> log, int timeoutMs)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using (var p = new Process { StartInfo = psi })
            {
                var sb = new StringBuilder();
                p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (sb) sb.AppendLine(e.Data); };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    if (log != null) log("  (timeout) " + Path.GetFileName(file));
                    return -1;
                }
                p.WaitForExit();
                if (log != null)
                {
                    string o;
                    lock (sb) o = sb.ToString().Trim();
                    if (o.Length > 0) log("  " + (o.Length > 600 ? o.Substring(0, 600) + "…" : o));
                }
                return p.ExitCode;
            }
        }

        public static string Capture(string file, string args, int timeoutMs)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit(timeoutMs);
                return o;
            }
        }
    }

    public static class Paths
    {
        public static string ProgramFiles { get { return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); } }
        public static string Tailscale { get { return Path.Combine(ProgramFiles, @"Tailscale\tailscale.exe"); } }
        public static string RustDesk
        {
            get
            {
                string a = Path.Combine(ProgramFiles, @"RustDesk\rustdesk.exe");
                if (File.Exists(a)) return a;
                // the 32-bit build used on Windows 7 may land in Program Files (x86)
                string b = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"RustDesk\rustdesk.exe");
                return File.Exists(b) ? b : a;
            }
        }
        public static string HostDir { get { return Path.Combine(ProgramFiles, "AgentBridge"); } }
        public static string HostExe { get { return Path.Combine(HostDir, "AgentBridgeHost.exe"); } }
        public static string DataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "AgentBridge"); } }
        public static string HostCfg { get { return Path.Combine(DataDir, "host.cfg"); } }
        public static string HostLog { get { return Path.Combine(DataDir, "sessions.log"); } }
        public const string Pipe = "AgentBridgeHost";
        public const int RustDeskPort = 21118;
        public const int UpdatePort = 47110; // hosts fetch signed updates from the admin laptop over Tailscale
        public const string HostTag = "tag:agent-host";
    }

    // Official installers that travel inside the package. Each must match its SHA-256 before it runs;
    // if one is missing from the package, the host downloads it from the same official address.
    public static class Installers
    {
        public const string Tailscale = "tailscale-setup-1.106.5-amd64.msi";
        public const string RustDesk = "rustdesk-1.5.5-x86_64.msi";
        // Windows 7: the last Tailscale that runs there, its required Windows hotfix, and RustDesk's 32-bit build.
        public const string Tailscale7x64 = "tailscale-setup-1.44.3-amd64.msi";
        public const string Tailscale7x86 = "tailscale-setup-1.44.3-x86.msi";
        public const string Hotfix7x64 = "Windows6.1-KB2921916-x64.msu";
        public const string Hotfix7x86 = "Windows6.1-KB2921916-x86.msu";
        public const string RustDesk7 = "rustdesk-1.5.5-x86-sciter.exe";

        public static readonly string[] Normal = { Tailscale, RustDesk };
        public static readonly string[] Win7 = { Tailscale7x64, Tailscale7x86, Hotfix7x64, Hotfix7x86, RustDesk7 };

        public static readonly Dictionary<string, string[]> Known = new Dictionary<string, string[]>
        {
            { Tailscale, new[] { "d1ac89d55bbc069f17edc3b8f6cb5f22c279b91b39bec9b6c3bda0de9e9aeb9d", "https://pkgs.tailscale.com/stable/" + Tailscale } },
            { RustDesk, new[] { "ce62a2b8a9071c295eb7a8661854005caeca502a27d99fee377ebc5e775efa8b", "https://github.com/rustdesk/rustdesk/releases/download/1.5.5/" + RustDesk } },
            { Tailscale7x64, new[] { "d119ec69c3f4a38872a43345c95f87effff0d2285ae4a1fef37ff8adf5d50e58", "https://pkgs.tailscale.com/stable/" + Tailscale7x64 } },
            { Tailscale7x86, new[] { "6d718e2979846b3452992a565babdbd0736aa45fd073c68dfb932631402e8a5d", "https://pkgs.tailscale.com/stable/" + Tailscale7x86 } },
            { Hotfix7x64, new[] { "39d978285d01ee4c0dfe9e2462bc4c948260aaf041aaa04faef3275f6d46a773", "https://pkgs.tailscale.com/mirror/" + Hotfix7x64 } },
            { Hotfix7x86, new[] { "25bf6432519dd67c8c055cbecaa1139359024ec5dfac7c1ef6cec0ed06b327ea", "https://pkgs.tailscale.com/mirror/" + Hotfix7x86 } },
            { RustDesk7, new[] { "dca7952826f226cded9840240f47064acfa851dcfaadfb7d34db6cc46617b1d2", "https://github.com/rustdesk/rustdesk/releases/download/1.5.5/" + RustDesk7 } },
        };

        public static string Sha(string file)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        public static bool Ok(string file)
        {
            string[] k;
            return File.Exists(file) && Known.TryGetValue(Path.GetFileName(file), out k) && Sha(file) == k[0];
        }
    }

    // Signed host updates. The admin laptop keeps the private key; every host gets only the public key.
    // A host installs an update only if its version is newer and the signature matches, so a stolen
    // or compromised PC can't push code to the others.
    public static class Updates
    {
        static string Payload(string ver, string sha) { return "agent-bridge-update\n" + ver + "\n" + sha; }

        static RSACryptoServiceProvider Rsa(string xml)
        {
            var rsa = new RSACryptoServiceProvider(new CspParameters(24)) { PersistKeyInCsp = false }; // 24 = RSA + AES provider (SHA-256)
            if (xml != null) rsa.FromXmlString(xml);
            return rsa;
        }

        public static void NewKeys(out string pub, out string priv)
        {
            using (var rsa = new RSACryptoServiceProvider(3072, new CspParameters(24)) { PersistKeyInCsp = false })
            { pub = rsa.ToXmlString(false); priv = rsa.ToXmlString(true); }
        }

        public static string Sign(string privXml, string ver, string sha)
        {
            using (var rsa = Rsa(privXml))
                return Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(Payload(ver, sha)), "SHA256"));
        }

        public static bool Verify(string pubXml, string ver, string sha, string sig)
        {
            try
            {
                using (var rsa = Rsa(pubXml))
                    return rsa.VerifyData(Encoding.UTF8.GetBytes(Payload(ver, sha)), "SHA256", Convert.FromBase64String(sig));
            }
            catch { return false; }
        }

        // The list of extra admin devices (the IT phone) that each PC accepts, signed like an update.
        static string AllowPayload(string csv) { return "agent-bridge-allow\n" + csv; }

        public static string SignAllow(string privXml, string csv)
        {
            using (var rsa = Rsa(privXml))
                return Convert.ToBase64String(rsa.SignData(Encoding.UTF8.GetBytes(AllowPayload(csv)), "SHA256"));
        }

        public static bool VerifyAllow(string pubXml, string csv, string sig)
        {
            try
            {
                using (var rsa = Rsa(pubXml))
                    return rsa.VerifyData(Encoding.UTF8.GetBytes(AllowPayload(csv)), "SHA256", Convert.FromBase64String(sig));
            }
            catch { return false; }
        }

        // Only Tailscale addresses (100.64.0.0/10), at most 10, comma-separated.
        public static bool AllowOk(string csv)
        {
            if (csv == "") return true;
            var ips = csv.Split(',');
            if (ips.Length > 10) return false;
            foreach (var s in ips)
            {
                System.Net.IPAddress a;
                if (!System.Net.IPAddress.TryParse(s, out a) || a.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) return false;
                var b = a.GetAddressBytes();
                if (b[0] != 100 || b[1] < 64 || b[1] > 127) return false;
            }
            return true;
        }

        public static string Sha(byte[] data)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        // "a newer than b" for versions like 2026.12.13.1430; anything unparseable is never newer.
        public static bool Newer(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(a ?? "", out va)) return false;
            if (!Version.TryParse(b ?? "", out vb)) return true;
            return va > vb;
        }
    }
}
