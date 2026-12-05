using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

using System.Windows.Forms;
using OkulZili.Core;

namespace OkulZili
{
    static class Program
    {
        const string MutexName = @"Local\OkulZili.SingleInstance";
        const string ShowEventName = @"Local\OkulZili.ShowWindow";

        [STAThread]
        static int Main(string[] args)
        {
            bool tray = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
            // Olay önce oluşturulur: ikinci kopya her zaman açabilsin.
            using (var showEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowEventName))
            {
                bool created;
                using (var mutex = new System.Threading.Mutex(true, MutexName, out created))
                {
                    if (!created)
                    {
                        if (!tray) showEvent.Set();
                        return 0;
                    }
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.ThreadException += (s, e) => ReportCrash(e.Exception);
                    AppDomain.CurrentDomain.UnhandledException += (s, e) => ReportCrash(e.ExceptionObject as Exception);
                    var app = new BellApp(!tray, showEvent);
                    Application.Run(app);
                    GC.KeepAlive(mutex);
                }
            }
            return 0;
        }

        static void ReportCrash(Exception ex)
        {
            Journal.Write("Hata", "-", "Beklenmeyen hata: " + (ex == null ? "?" : ex.ToString().Replace("\r", " ").Replace("\n", " ")));
            try { MessageBox.Show("Beklenmeyen bir hata oluştu:\n\n" + (ex == null ? "?" : ex.Message) + "\n\nAyrıntı günlük dosyasına yazıldı.", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            catch { }
        }
    }

    /// <summary>Uygulamanın kalbi: ayarlar, zamanlayıcı, tepsi simgesi, zil çalma.</summary>
    sealed class BellApp : ApplicationContext
    {
        public BellConfig Config { get; private set; }
        readonly ConfigStore store = new ConfigStore(AppPaths.ConfigFile);
        readonly NotifyIcon tray = new NotifyIcon();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 500 };
        readonly Icon icon = IconFactory.CreateBell(32);
        readonly ToolStripMenuItem muteItem = new ToolStripMenuItem("Zilleri Sustur") { CheckOnClick = false };
        readonly System.Threading.RegisteredWaitHandle waitReg;
        MainForm form;
        DateTime last = DateTime.Now;
        volatile bool showRequested;
        bool exiting;
        bool logWarned;

        /// <summary>Ayar herhangi bir yerden değişince (ve kaydedilince) tetiklenir.</summary>
        public event EventHandler ConfigChanged;
        /// <summary>Saniyede ~2 kez tetiklenir; arayüz saatini güncellemek için.</summary>
        public event EventHandler Tick;

        public BellApp(bool showWindow, System.Threading.EventWaitHandle showEvent)
        {
            string startupProblem = null;
            try { AppPaths.EnsureDefaultSounds(); }
            catch (Exception ex) { startupProblem = "Varsayılan sesler yazılamadı: " + ex.Message; }

            Config = store.Load();
            bool dirty = store.IsFirstRun;
            foreach (BellType t in Enum.GetValues(typeof(BellType)))
                if (string.IsNullOrWhiteSpace(Config.DefaultSoundFor(t))) { SetDefaultSound(t, AppPaths.DefaultSoundPath(t)); dirty = true; }
            if (dirty) TrySave(false);

            var warning = store.LoadWarning;
            if (warning != null) Journal.Write("Ayar", "-", warning);

            tray.Icon = icon;
            tray.Text = "Okul Zili";
            tray.ContextMenuStrip = BuildMenu();
            tray.DoubleClick += (s, e) => ShowMain();
            tray.Visible = true;

            ApplySystemSettings(true);
            last = DateTime.Now;
            timer.Tick += OnTimer;
            timer.Start();

            waitReg = System.Threading.ThreadPool.RegisterWaitForSingleObject(showEvent, (st, to) => showRequested = true, null, -1, false);

            Journal.Write("Başlangıç", "-", "Program başladı");
            if (warning != null) MessageBox.Show(warning, "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            if (startupProblem != null) Notify("Okul Zili", startupProblem, ToolTipIcon.Warning);
            if (showWindow) ShowMain();
        }

        public void SetDefaultSound(BellType t, string path)
        {
            switch (t)
            {
                case BellType.Ogrenci: Config.StudentSound = path; break;
                case BellType.Ogretmen: Config.TeacherSound = path; break;
                default: Config.ExitSound = path; break;
            }
        }

        ContextMenuStrip BuildMenu()
        {
            var m = new ContextMenuStrip();
            var show = new ToolStripMenuItem("Göster");
            show.Click += (s, e) => ShowMain();
            show.Font = new Font(show.Font, FontStyle.Bold);
            muteItem.Click += (s, e) => { Config.Muted = !Config.Muted; Commit(); };
            var play = new ToolStripMenuItem("Şimdi Çal");
            foreach (BellType t in Enum.GetValues(typeof(BellType)))
            {
                var type = t;
                var it = new ToolStripMenuItem(Tr.TypeName(t));
                it.Click += (s, e) => PlayTest(type);
                play.DropDownItems.Add(it);
            }
            var exit = new ToolStripMenuItem("Çıkış");
            exit.Click += (s, e) => ExitApp(true);
            m.Items.AddRange(new ToolStripItem[] { show, muteItem, play, new ToolStripSeparator(), exit });
            m.Opening += (s, e) => RefreshMuteItem();
            return m;
        }

        void RefreshMuteItem()
        {
            muteItem.Checked = Config.Muted;
            muteItem.Text = Config.Muted ? "Zilleri Aç (şu an susturulmuş)" : "Zilleri Sustur";
        }

        public void ShowMain()
        {
            if (form == null || form.IsDisposed) form = new MainForm(this);
            if (!form.Visible) form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
            form.BringToFront();
        }

        public Form MainWindow { get { return form != null && !form.IsDisposed && form.Visible ? form : null; } }

        /// <summary>Ayarı kaydeder ve diğer ekranlara bildirir. Kayıt hatası kullanıcıya gösterilir.</summary>
        public bool Commit()
        {
            bool ok = TrySave(true);
            ApplySystemSettings(false);
            RefreshMuteItem();
            var h = ConfigChanged;
            if (h != null) h(this, EventArgs.Empty);
            return ok;
        }

        bool TrySave(bool showError)
        {
            try { store.Save(Config); return true; }
            catch (Exception ex)
            {
                Journal.Write("Ayar", "-", "Kayıt hatası: " + ex.Message);
                if (showError)
                    MessageBox.Show(MainWindow, "Ayarlar kaydedilemedi:\n" + ex.Message + "\n\nDeğişiklikler program kapanınca kaybolabilir.", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        string lastAutoStartError;
        void ApplySystemSettings(bool startup)
        {
            PowerGuard.Apply(Config.PreventSleep);
            var err = AutoStart.Sync(Config.StartWithWindows);
            if (err != null && err != lastAutoStartError) { Notify("Okul Zili", err, ToolTipIcon.Warning); Journal.Write("Ayar", "-", err); }
            lastAutoStartError = err;
        }

        DateTime lastTickWarn = DateTime.MinValue;

        void OnTimer(object sender, EventArgs e)
        {
            try { OnTimerCore(); }
            catch (Exception ex)
            {
                // Her 500 ms hata kutusu açılmasın: günlüğe yaz, kullanıcıya en çok 10 dakikada bir balonla bildir.
                Journal.Write("Hata", "-", "Zamanlayıcı hatası: " + ex.ToString().Replace("\r", " ").Replace("\n", " "));
                if (DateTime.Now - lastTickWarn > TimeSpan.FromMinutes(10))
                {
                    lastTickWarn = DateTime.Now;
                    Notify("Okul Zili", "Beklenmeyen bir hata oluştu: " + ex.Message + "\nAyrıntı günlükte. Ziller çalmayabilir; sorun sürerse programı yeniden başlatın.", ToolTipIcon.Error);
                }
            }
        }

        void OnTimerCore()
        {
            var now = DateTime.Now;
            if (showRequested) { showRequested = false; ShowMain(); }
            Audio.Poll();
            IList<BellEntry> due;
            try { due = BellScheduler.GetDueBells(Config, last, now); }
            finally { last = BellScheduler.NextLastCheck(last, now); }
            if (due.Count > 0) RingDue(due);
            if (Journal.LastError != null && !logWarned)
            {
                logWarned = true;
                Notify("Okul Zili", "Günlük dosyasına yazılamıyor: " + Journal.LastError, ToolTipIcon.Warning);
            }
            var h = Tick;
            if (h != null) h(this, EventArgs.Empty);
        }

        /// <summary>Aynı anda birden çok zil düşerse yalnız sonuncusu çalınır; diğerleri günlüğe "atlandı" yazılır.</summary>
        void RingDue(IList<BellEntry> due)
        {
            for (int i = 0; i < due.Count - 1; i++)
                Journal.Write(Tr.TypeName(due[i].Type), due[i].Label, "Atlandı (aynı anda başka zil de vardı)");
            Ring(due[due.Count - 1], false);
        }

        public void PlayTest(BellType t)
        {
            Ring(new BellEntry(DateTime.Now.TimeOfDay, t, "Deneme"), true);
        }

        void Ring(BellEntry e, bool test)
        {
            string path = Config.SoundFor(e);
            string err = Audio.Play(path, Config.Volume, Config.MaxPlaySeconds);
            string result = test ? "Deneme çalındı" : "Çalındı";
            var balloon = ToolTipIcon.Info;
            string text = Tr.TypeName(e.Type) + " zili" + (string.IsNullOrEmpty(e.Label) ? "" : " - " + e.Label);
            if (err != null)
            {
                string fallback = AppPaths.DefaultSoundPath(e.Type);
                string err2 = path == fallback ? err : Audio.Play(fallback, Config.Volume, Config.MaxPlaySeconds);
                if (err2 == null) result = "HATA: " + err + " -> varsayılan ses çalındı";
                else result = "HATA: " + err + " ; varsayılan ses de çalınamadı: " + err2;
                text += "\nUyarı: " + (err2 == null ? "ses dosyası kullanılamadı, varsayılan ses çalındı." : "ses çalınamadı!");
                balloon = ToolTipIcon.Warning;
            }
            Journal.Write(Tr.TypeName(e.Type), e.Label, result);
            Notify(test ? "Zil denemesi" : "Zil çalıyor", text, balloon);
        }

        public void Notify(string title, string text, ToolTipIcon icon)
        {
            try { tray.ShowBalloonTip(5000, title, text, icon); } catch { }
        }

        /// <summary>Pencere kapatma düğmesi: gizle, ilk seferde bilgi ver.</summary>
        public void OnWindowHidden()
        {
            if (!Config.TrayHintShown)
            {
                Config.TrayHintShown = true;
                TrySave(false);
                Notify("Okul Zili çalışmaya devam ediyor", "Pencere kapatıldı ama program arka planda çalışıyor; ziller çalmaya devam eder. Tamamen kapatmak için tepsi simgesine sağ tıklayıp Çıkış'ı seçin.", ToolTipIcon.Info);
            }
        }

        public bool Exiting { get { return exiting; } }

        public void ExitApp(bool ask)
        {
            if (ask)
            {
                var r = MessageBox.Show(MainWindow, "Program kapanırsa ziller çalmaz.\n\nYine de çıkmak istiyor musunuz?", "Okul Zili",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) return;
            }
            exiting = true;
            timer.Stop();
            Audio.Stop();
            PowerGuard.Apply(false);
            Journal.Write("Çıkış", "-", "Program kapandı");
            tray.Visible = false;
            tray.Dispose();
            if (waitReg != null) waitReg.Unregister(null);
            if (form != null && !form.IsDisposed) form.Close();
            ExitThread();
        }
    }
}
