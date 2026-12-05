using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using OkulZili.Core;

namespace OkulZili
{
    static class AppPaths
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OkulZili");
        public static readonly string ConfigFile = Path.Combine(Dir, "ayarlar.xml");
        public static readonly string LogFile = Path.Combine(Dir, "gunluk.txt");
        public static readonly string SoundsDir = Path.Combine(Dir, "sesler");

        public static string DefaultSoundPath(BellType t)
        {
            switch (t)
            {
                case BellType.Ogrenci: return Path.Combine(SoundsDir, "ogrenci.wav");
                case BellType.Ogretmen: return Path.Combine(SoundsDir, "ogretmen.wav");
                default: return Path.Combine(SoundsDir, "cikis.wav");
            }
        }

        /// <summary>Sentezlenen varsayılan sesleri (eksikse) diske yazar.</summary>
        public static void EnsureDefaultSounds()
        {
            Directory.CreateDirectory(SoundsDir);
            foreach (BellType t in Enum.GetValues(typeof(BellType)))
            {
                var p = DefaultSoundPath(t);
                if (!File.Exists(p) || new FileInfo(p).Length < 100) File.WriteAllBytes(p, BellSoundSynth.Create(t));
            }
        }
    }

    static class Tr
    {
        public static readonly CultureInfo Culture = new CultureInfo("tr-TR");

        public static string TypeName(BellType t)
        {
            switch (t)
            {
                case BellType.Ogrenci: return "Öğrenci";
                case BellType.Ogretmen: return "Öğretmen";
                default: return "Çıkış";
            }
        }

        public static readonly string[] DayNames = { "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi", "Pazar" };

        public static string DayName(DayOfWeek d) { return DayNames[BellConfig.DayIndex(d)]; }

        public static string Hm(TimeSpan t) { return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", (int)t.TotalHours, t.Minutes); }
    }

    /// <summary>Günlük dosyası: tarih saat, tür, etiket, sonuç.</summary>
    static class Journal
    {
        static readonly object gate = new object();
        public static string LastError;

        public static void Write(string type, string label, string result)
        {
            try
            {
                lock (gate)
                {
                    Directory.CreateDirectory(AppPaths.Dir);
                    File.AppendAllText(AppPaths.LogFile,
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\t" + type + "\t" + label + "\t" + result + Environment.NewLine,
                        new UTF8Encoding(true));
                }
                LastError = null;
            }
            catch (Exception ex) { LastError = ex.Message; }
        }
    }

    static class Native
    {
        [DllImport("kernel32.dll")]
        public static extern uint SetThreadExecutionState(uint flags);
        public const uint ES_CONTINUOUS = 0x80000000, ES_SYSTEM_REQUIRED = 0x00000001;

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern int mciSendString(string command, StringBuilder ret, int retLen, IntPtr hwnd);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern bool mciGetErrorString(int err, StringBuilder buf, int len);
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr h);
    }

    static class PowerGuard
    {
        /// <summary>Sistemin uyumasını engeller (ekran kapanabilir) ya da engeli kaldırır.</summary>
        public static void Apply(bool prevent)
        {
            Native.SetThreadExecutionState(prevent ? Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED : Native.ES_CONTINUOUS);
        }
    }

    static class AutoStart
    {
        const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "OkulZili";

        static string Wanted() { return "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --tray"; }

        /// <summary>Kaydı ayarla eşitler (exe taşındıysa yol güncellenir). Hata olursa metin döner.</summary>
        public static string Sync(bool enabled)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    if (k == null) return "Kayıt defteri anahtarı açılamadı.";
                    var cur = k.GetValue(ValueName) as string;
                    if (enabled) { if (cur != Wanted()) k.SetValue(ValueName, Wanted(), RegistryValueKind.String); }
                    else if (cur != null) k.DeleteValue(ValueName, false);
                }
                return null;
            }
            catch (Exception ex) { return "Otomatik başlatma ayarlanamadı: " + ex.Message; }
        }
    }

    /// <summary>winmm MCI ile WAV/MP3 çalma. Tek ses aynı anda çalar; yenisi öncekini keser.</summary>
    static class Audio
    {
        const string Alias = "okulzili_ses";
        static bool open;
        static DateTime started;
        static int maxSeconds;

        static string Err(int code)
        {
            var sb = new StringBuilder(256);
            return Native.mciGetErrorString(code, sb, sb.Capacity) ? sb.ToString() : "MCI hata " + code;
        }

        /// <summary>Çalmaya başlar. Başarısızsa hata metni, başarılıysa null döner.</summary>
        public static string Play(string path, int volumePercent, int maxSec)
        {
            Stop();
            if (string.IsNullOrWhiteSpace(path)) return "Ses dosyası belirtilmemiş.";
            if (!File.Exists(path)) return "Ses dosyası bulunamadı: " + path;
            int r = Native.mciSendString("open \"" + path.Replace("\"", "") + "\" type mpegvideo alias " + Alias, null, 0, IntPtr.Zero);
            if (r != 0) return "Ses dosyası açılamadı (" + Err(r) + "): " + path;
            open = true;
            int vol = Math.Max(0, Math.Min(100, volumePercent)) * 10;
            Native.mciSendString("setaudio " + Alias + " volume to " + vol, null, 0, IntPtr.Zero);
            r = Native.mciSendString("play " + Alias, null, 0, IntPtr.Zero);
            if (r != 0) { var m = Err(r); Stop(); return "Ses çalınamadı (" + m + "): " + path; }
            started = DateTime.UtcNow; maxSeconds = maxSec;
            return null;
        }

        public static void Stop()
        {
            if (!open) return;
            Native.mciSendString("stop " + Alias, null, 0, IntPtr.Zero);
            Native.mciSendString("close " + Alias, null, 0, IntPtr.Zero);
            open = false;
        }

        /// <summary>Düzenli çağrılır: süre dolduysa ya da ses bittiyse kapatır.</summary>
        public static void Poll()
        {
            if (!open) return;
            if (maxSeconds > 0 && (DateTime.UtcNow - started).TotalSeconds >= maxSeconds) { Stop(); return; }
            var sb = new StringBuilder(64);
            int r = Native.mciSendString("status " + Alias + " mode", sb, sb.Capacity, IntPtr.Zero);
            if (r != 0 || sb.ToString() == "stopped") Stop();
        }
    }

    static class IconFactory
    {
        public static Icon CreateBell(int size)
        {
            using (var bmp = new Bitmap(size, size))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    float s = size / 32f;
                    using (var gold = new SolidBrush(Color.FromArgb(240, 176, 24)))
                    using (var dark = new Pen(Color.FromArgb(150, 100, 0), Math.Max(1f, 1.2f * s)))
                    using (var path = new GraphicsPath())
                    {
                        // Zil gövdesi
                        path.AddBezier(7 * s, 24 * s, 9 * s, 22 * s, 8 * s, 17 * s, 9 * s, 13 * s);
                        path.AddBezier(9 * s, 13 * s, 10 * s, 7 * s, 22 * s, 7 * s, 23 * s, 13 * s);
                        path.AddBezier(23 * s, 13 * s, 24 * s, 17 * s, 23 * s, 22 * s, 25 * s, 24 * s);
                        path.CloseFigure();
                        g.FillPath(gold, path);
                        g.DrawPath(dark, path);
                        g.FillEllipse(gold, 14 * s, 3 * s, 4 * s, 4 * s);                  // tepe topuzu
                        g.DrawEllipse(dark, 14 * s, 3 * s, 4 * s, 4 * s);
                        g.FillEllipse(dark.Brush, 13 * s, 24.5f * s, 6 * s, 5 * s);        // dil
                    }
                }
                IntPtr h = bmp.GetHicon();
                try { using (var tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone(); }
                finally { Native.DestroyIcon(h); }
            }
        }
    }
}
