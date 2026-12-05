using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OkulZili.Core;

namespace OkulZili
{
    sealed class MainForm : Form
    {
        readonly BellApp app;

        public MainForm(BellApp app)
        {
            this.app = app;
            Text = "Okul Zili";
            Icon = IconFactory.CreateBell(32);
            Font = new Font("Segoe UI", 10f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(900, 620);
            MinimumSize = new Size(760, 520);

            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
            AddTab(tabs, "Bugün", new TodayTab(app));
            AddTab(tabs, "Programlar", new ProgramsTab(app));
            AddTab(tabs, "Haftalık Plan", new WeekTab(app));
            AddTab(tabs, "Ayarlar", new SettingsTab(app));
            Controls.Add(tabs);
        }

        static void AddTab(TabControl tabs, string title, Control c)
        {
            var page = new TabPage(title) { Padding = new Padding(8) };
            c.Dock = DockStyle.Fill;
            page.Controls.Add(c);
            tabs.TabPages.Add(page);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!app.Exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                Audio.Stop();
                app.OnWindowHidden();
                return;
            }
            base.OnFormClosing(e);
        }
    }

    // ---------------------------------------------------------------- Bugün
    sealed class TodayTab : UserControl
    {
        readonly BellApp app;
        readonly Label clock = new Label { AutoSize = true, Font = new Font("Segoe UI", 44f, FontStyle.Bold), Margin = new Padding(0) };
        readonly Label date = new Label { AutoSize = true, Font = new Font("Segoe UI", 15f), Margin = new Padding(3, 0, 3, 0) };
        readonly Label program = new Label { AutoSize = true, Font = new Font("Segoe UI", 11f), ForeColor = Color.FromArgb(70, 70, 70), Margin = new Padding(3, 2, 3, 0) };
        readonly Label next = new Label { AutoSize = true, Font = new Font("Segoe UI", 13f, FontStyle.Bold), Margin = new Padding(3, 8, 3, 0) };
        readonly Label countdown = new Label { AutoSize = true, Font = new Font("Segoe UI", 12f), Margin = new Padding(3, 0, 3, 6) };
        readonly ListView list = new ListView { View = View.Details, FullRowSelect = true, HideSelection = true, Dock = DockStyle.Fill, MultiSelect = false };
        readonly Button mute;
        DateTime builtFor = DateTime.MinValue;
        bool dirty = true;
        DateTime highlighted;
        Font boldFont;

        public TodayTab(BellApp app)
        {
            this.app = app;
            list.Columns.Add("Saat", 80); list.Columns.Add("Tür", 100); list.Columns.Add("Açıklama", 260); list.Columns.Add("Durum", 140);
            mute = UI.Btn("", (s, e) => { app.Config.Muted = !app.Config.Muted; app.Commit(); });

            var head = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
            head.Controls.AddRange(new Control[] { clock, date, program, next, countdown });

            var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            buttons.Controls.Add(mute);
            buttons.Controls.Add(new Label { Text = "   Deneme çal:", AutoSize = true, Margin = new Padding(12, 9, 3, 3) });
            foreach (BellType t in Enum.GetValues(typeof(BellType)))
            {
                var type = t;
                buttons.Controls.Add(UI.Btn(Tr.TypeName(t), (s, e) => app.PlayTest(type)));
            }
            buttons.Controls.Add(UI.Btn("Sesi durdur", (s, e) => Audio.Stop()));

            var t0 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            t0.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t0.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t0.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t0.Controls.Add(head, 0, 0); t0.Controls.Add(list, 0, 1); t0.Controls.Add(buttons, 0, 2);
            Controls.Add(t0);

            app.ConfigChanged += (s, e) => dirty = true;
            app.Tick += (s, e) => { if (IsHandleCreated && Visible) Refresh2(); };
            VisibleChanged += (s, e) => { if (Visible) { dirty = true; Refresh2(); } };
        }

        void Refresh2()
        {
            var now = DateTime.Now;
            clock.Text = now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            date.Text = now.ToString("d MMMM yyyy", Tr.Culture) + " " + Tr.DayName(now.DayOfWeek);
            var cfg = app.Config;
            var prog = BellScheduler.GetProgramFor(cfg, now.DayOfWeek);
            bool holiday = BellScheduler.IsHoliday(cfg, now);
            program.Text = holiday ? "Bugün tatil günü: zil çalmaz"
                : prog == null ? "Bugün için program atanmamış: zil çalmaz"
                : "Bugünün programı: " + prog.Name;
            mute.Text = cfg.Muted ? "Zilleri Aç" : "Zilleri Sustur";

            var nb = BellScheduler.NextBell(cfg, now);
            if (nb == null) { next.Text = "Sıradaki zil: yok"; countdown.Text = "Önümüzdeki 7 günde çalacak zil bulunmuyor."; }
            else
            {
                string when = nb.When.Date == now.Date ? "" : nb.When.Date == now.Date.AddDays(1) ? "yarın " : Tr.DayName(nb.When.DayOfWeek) + " ";
                next.Text = "Sıradaki zil: " + when + nb.When.ToString("HH:mm", CultureInfo.InvariantCulture) + " - " + Tr.TypeName(nb.Entry.Type) + " - " + nb.Entry.Label;
                var left = nb.When - now;
                string cd = left.TotalDays >= 1 ? string.Format("{0} gün {1} sa {2} dk", left.Days, left.Hours, left.Minutes)
                    : left.TotalHours >= 1 ? string.Format("{0} sa {1:00} dk {2:00} sn", left.Hours, left.Minutes, left.Seconds)
                    : string.Format("{0} dk {1:00} sn", left.Minutes, left.Seconds);
                countdown.Text = "Kalan süre: " + cd + (cfg.Muted ? "   (zil susturulmuş, çalmayacak!)" : "");
            }
            countdown.ForeColor = cfg.Muted ? Color.Firebrick : SystemColors.ControlText;

            DateTime hl = nb != null && nb.When.Date == now.Date ? nb.When : DateTime.MinValue;
            if (dirty || builtFor != now.Date) { Rebuild(prog, holiday, now); dirty = false; builtFor = now.Date; highlighted = DateTime.MaxValue; }
            if (hl != highlighted || now.Second == 0) { PaintRows(now, hl); highlighted = hl; }
        }

        void Rebuild(DayProgram prog, bool holiday, DateTime now)
        {
            list.BeginUpdate();
            list.Items.Clear();
            if (prog != null)
                foreach (var e in prog.Entries)
                {
                    var it = new ListViewItem(new[] { Tr.Hm(e.Time), Tr.TypeName(e.Type), e.Label, "" }) { Tag = e };
                    list.Items.Add(it);
                }
            list.EndUpdate();
        }

        void PaintRows(DateTime now, DateTime nextTime)
        {
            var tf = list.Font;
            if (boldFont == null) boldFont = new Font(tf, FontStyle.Bold);
            bool holiday = BellScheduler.IsHoliday(app.Config, now);
            foreach (ListViewItem it in list.Items)
            {
                var e = (BellEntry)it.Tag;
                var t = now.Date + e.Time;
                bool isNext = !holiday && nextTime != DateTime.MinValue && t == nextTime;
                string status = holiday ? "Tatil" : !e.Enabled ? "kapalı" : t <= now ? "geçti" : isNext ? "sıradaki" : "";
                if (!holiday && app.Config.Muted && e.Enabled && t > now) status = status == "" ? "susturulmuş" : status + " (susturulmuş)";
                it.SubItems[3].Text = status;
                it.ForeColor = holiday || !e.Enabled || t <= now ? Color.Gray : SystemColors.ControlText;
                it.BackColor = isNext ? Color.FromArgb(255, 241, 170) : list.BackColor;
                it.Font = isNext ? boldFont : tf;
            }
        }
    }

    // ------------------------------------------------------------ Programlar
    sealed class ProgramsTab : UserControl
    {
        readonly BellApp app;
        readonly ListBox programs = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, DisplayMember = "Name" };
        readonly ListView bells = new ListView { View = View.Details, FullRowSelect = true, GridLines = true, MultiSelect = true, Dock = DockStyle.Fill, HideSelection = false };
        bool loading;

        public ProgramsTab(BellApp app)
        {
            this.app = app;
            bells.Columns.Add("Saat", 70); bells.Columns.Add("Tür", 90); bells.Columns.Add("Açıklama", 150);
            bells.Columns.Add("Ses dosyası", 220); bells.Columns.Add("Etkin", 60);

            var leftBtns = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            leftBtns.Controls.AddRange(new Control[] {
                UI.Btn("Yeni...", (s, e) => NewProgram()), UI.Btn("Yeniden Adlandır...", (s, e) => Rename()),
                UI.Btn("Kopyala", (s, e) => Copy()), UI.Btn("Sil", (s, e) => DeleteProgram()) });
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(new Label { Text = "Programlar", AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold) }, 0, 0);
            left.Controls.Add(programs, 0, 1); left.Controls.Add(leftBtns, 0, 2);

            var rightBtns = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            rightBtns.Controls.AddRange(new Control[] {
                UI.Btn("Ekle...", (s, e) => AddBell()), UI.Btn("Düzenle...", (s, e) => EditBell()), UI.Btn("Sil", (s, e) => DeleteBells()),
                UI.Btn("Ders Programı Oluştur...", (s, e) => Generate()) });
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var title = new Label { Text = "Zil listesi", AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            right.Controls.Add(title, 0, 0); right.Controls.Add(bells, 0, 1); right.Controls.Add(rightBtns, 0, 2);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 28));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 72));
            root.Controls.Add(left, 0, 0); root.Controls.Add(right, 1, 0);
            Controls.Add(root);

            programs.SelectedIndexChanged += (s, e) => { if (!loading) ShowBells(null); };
            bells.DoubleClick += (s, e) => EditBell();
            bells.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) DeleteBells(); };
            app.ConfigChanged += (s, e) => Reload();
            Reload();
        }

        DayProgram Current { get { return programs.SelectedItem as DayProgram; } }

        void Reload()
        {
            loading = true;
            var keepProg = Current != null ? Current.Id : Guid.Empty;
            var keepEntries = bells.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag).ToList();
            programs.BeginUpdate();
            programs.Items.Clear();
            foreach (var p in app.Config.Programs) programs.Items.Add(p);
            var sel = app.Config.Programs.FirstOrDefault(p => p.Id == keepProg) ?? app.Config.Programs.FirstOrDefault();
            if (sel != null) programs.SelectedItem = sel;
            programs.EndUpdate();
            loading = false;
            ShowBells(keepEntries);
        }

        void ShowBells(List<object> select)
        {
            bells.BeginUpdate();
            bells.Items.Clear();
            var p = Current;
            if (p != null)
                foreach (var e in p.Entries)
                {
                    string snd = string.IsNullOrWhiteSpace(e.SoundFile) ? "(varsayılan)" : e.SoundFile;
                    var it = new ListViewItem(new[] { Tr.Hm(e.Time), Tr.TypeName(e.Type), e.Label, snd, e.Enabled ? "Evet" : "Hayır" }) { Tag = e };
                    if (!e.Enabled) it.ForeColor = Color.Gray;
                    it.Selected = select != null && select.Contains(e);
                    bells.Items.Add(it);
                }
            bells.EndUpdate();
        }

        void NewProgram()
        {
            var name = TextPrompt.Ask(FindForm(), "Yeni Program", "Program adı:", "");
            if (name == null) return;
            var p = new DayProgram { Name = name };
            app.Config.Programs.Add(p);
            app.Commit();
            programs.SelectedItem = p;
        }

        void Rename()
        {
            var p = Current; if (p == null) return;
            var name = TextPrompt.Ask(FindForm(), "Yeniden Adlandır", "Yeni ad:", p.Name);
            if (name == null) return;
            p.Name = name; app.Commit();
        }

        void Copy()
        {
            var p = Current; if (p == null) return;
            var c = p.Clone(p.Name + " (kopya)");
            app.Config.Programs.Add(c); app.Commit();
            programs.SelectedItem = c;
        }

        void DeleteProgram()
        {
            var p = Current; if (p == null) return;
            var days = Enumerable.Range(0, 7).Where(i => app.Config.DayAssignments[i] == p.Id).Select(i => Tr.DayNames[i]).ToList();
            string msg = "\"" + p.Name + "\" programı silinsin mi?";
            if (days.Count > 0) msg += "\n\nBu program şu günlere atanmış: " + string.Join(", ", days) + ".\nSilinirse bu günlerde zil çalmaz.";
            if (MessageBox.Show(FindForm(), msg, "Programı sil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            app.Config.RemoveProgram(p.Id);
            app.Commit();
        }

        void AddBell()
        {
            var p = Current; if (p == null) { NeedProgram(); return; }
            var def = new BellEntry(new TimeSpan(8, 30, 0), BellType.Ogretmen, "");
            using (var d = new BellEditDialog(app, def, p.Entries, "Zil Ekle"))
                if (d.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    p.Entries.Add(d.Result); p.SortEntries(); app.Commit();
                    SelectEntry(d.Result);
                }
        }

        void EditBell()
        {
            var p = Current; if (p == null) return;
            if (bells.SelectedItems.Count == 0) return;
            var e = (BellEntry)bells.SelectedItems[0].Tag;
            using (var d = new BellEditDialog(app, e, p.Entries.Where(x => x != e), "Zili Düzenle"))
                if (d.ShowDialog(FindForm()) == DialogResult.OK)
                {
                    int i = p.Entries.IndexOf(e);
                    var oldTime = e.Time;
                    p.Entries[i] = d.Result;
                    var delta = d.Result.Time - oldTime;
                    int n = delta == TimeSpan.Zero ? 0 : ScheduleShift.CountAfter(p.Entries, d.Result, oldTime);
                    if (n > 0)
                    {
                        int mins = (int)Math.Abs(delta.TotalMinutes);
                        string dir = delta > TimeSpan.Zero ? "ileri" : "geri";
                        var ask = MessageBox.Show(FindForm(),
                            "Zilin saati " + Tr.Hm(oldTime) + " → " + Tr.Hm(d.Result.Time) + " (" + mins + " dakika " + dir + ") alındı.\n\nBundan sonraki " + n + " zil de " + mins + " dakika " + dir + " alınsın mı?\n\nEvet: sonraki tüm ziller kaydırılır.\nHayır: yalnız bu zil değişir, diğer ziller aynı kalır.",
                            "Sonraki ziller", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                        if (ask == DialogResult.Yes && ScheduleShift.ShiftLater(p.Entries, d.Result, oldTime, delta) < 0)
                            MessageBox.Show(FindForm(), "Sonraki ziller kaydırılınca bazıları gün sınırının (00:00-23:59) dışına çıkacağı için hiçbiri kaydırılmadı.\nYalnız düzenlediğiniz zil değişti.",
                                "Kaydırılamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    p.SortEntries(); app.Commit();
                    SelectEntry(d.Result);
                }
        }

        void SelectEntry(BellEntry e)
        {
            foreach (ListViewItem it in bells.Items) { it.Selected = it.Tag == e; if (it.Tag == e) it.EnsureVisible(); }
        }

        void DeleteBells()
        {
            var p = Current; if (p == null || bells.SelectedItems.Count == 0) return;
            var sel = bells.SelectedItems.Cast<ListViewItem>().Select(i => (BellEntry)i.Tag).ToList();
            if (MessageBox.Show(FindForm(), sel.Count + " zil silinsin mi?", "Zili sil", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            p.Entries.RemoveAll(sel.Contains);
            app.Commit();
        }

        void Generate()
        {
            var p = Current; if (p == null) { NeedProgram(); return; }
            using (var d = new GeneratorDialog())
            {
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                var made = ScheduleGenerator.Generate(d.Result);
                if (p.Entries.Count > 0)
                {
                    var r = MessageBox.Show(FindForm(),
                        "\"" + p.Name + "\" programında " + p.Entries.Count + " zil var.\n\nEvet: mevcut liste silinip yenisi konur.\nHayır: yeni ziller mevcut listeye eklenir.\nİptal: hiçbir şey yapılmaz.",
                        "Mevcut liste", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button3);
                    if (r == DialogResult.Cancel) return;
                    if (r == DialogResult.Yes) p.Entries.Clear();
                }
                p.Entries.AddRange(made);
                p.SortEntries();
                app.Commit();
            }
        }

        void NeedProgram()
        {
            MessageBox.Show(FindForm(), "Önce soldan bir program seçin ya da yeni bir program oluşturun.", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    // --------------------------------------------------------- Haftalık Plan
    sealed class WeekTab : UserControl
    {
        sealed class Choice
        {
            public DayProgram Program;
            public string Text;
            public override string ToString() { return Text; }
        }

        readonly BellApp app;
        readonly ComboBox[] combos = new ComboBox[7];
        readonly ListBox holidays = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        readonly DateTimePicker picker = new DateTimePicker { Format = DateTimePickerFormat.Long, Width = 220 };
        bool loading;

        public WeekTab(BellApp app)
        {
            this.app = app;
            var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Dock = DockStyle.Fill };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 7; i++)
            {
                int idx = i;
                var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 280, Margin = new Padding(3, 3, 3, 3) };
                c.SelectedIndexChanged += (s, e) => OnPick(idx);
                combos[i] = c;
                grid.Controls.Add(new Label { Text = Tr.DayNames[i], AutoSize = true, Anchor = AnchorStyles.Left, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Margin = new Padding(3, 6, 20, 6) });
                grid.Controls.Add(c);
            }
            var shortcuts = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            shortcuts.Controls.Add(UI.Btn("Hafta içine aynı programı ata", (s, e) => CopyDay(0, 1, 4)));
            shortcuts.Controls.Add(UI.Btn("Hafta sonuna aynı programı ata", (s, e) => CopyDay(5, 6, 6)));
            var tip = new Label { Text = "Kısayollar: ilk düğme Pazartesi'nin programını Salı-Cuma'ya, ikincisi Cumartesi'nin programını Pazar'a atar.", AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(700, 0) };

            var hBtns = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            hBtns.Controls.Add(picker);
            hBtns.Controls.Add(UI.Btn("Tatil Ekle", (s, e) => AddHoliday()));
            hBtns.Controls.Add(UI.Btn("Seçileni Sil", (s, e) => RemoveHoliday()));

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 6 };
            for (int i = 0; i < 6; i++) root.RowStyles.Add(new RowStyle(i == 4 ? SizeType.Percent : SizeType.AutoSize, 100));
            root.Controls.Add(new Label { Text = "Her gün için çalacak programı seçin", AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Margin = new Padding(3, 3, 3, 6) }, 0, 0);
            root.Controls.Add(grid, 0, 1);
            var sc = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            sc.Controls.Add(shortcuts); sc.Controls.Add(tip);
            root.Controls.Add(sc, 0, 2);
            root.Controls.Add(new Label { Text = "Tatil günleri (bu tarihlerde zil çalmaz)", AutoSize = true, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Margin = new Padding(3, 14, 3, 3) }, 0, 3);
            root.Controls.Add(holidays, 0, 4);
            root.Controls.Add(hBtns, 0, 5);
            Controls.Add(root);

            app.ConfigChanged += (s, e) => Reload();
            Reload();
        }

        void Reload()
        {
            loading = true;
            for (int i = 0; i < 7; i++)
            {
                var c = combos[i];
                c.Items.Clear();
                c.Items.Add(new Choice { Program = null, Text = "— Zil yok —" });
                foreach (var p in app.Config.Programs) c.Items.Add(new Choice { Program = p, Text = p.Name });
                var assigned = app.Config.FindProgram(app.Config.DayAssignments[i]);
                c.SelectedIndex = assigned == null ? 0 : app.Config.Programs.IndexOf(assigned) + 1;
            }
            holidays.Items.Clear();
            foreach (var d in app.Config.Holidays.OrderBy(d => d)) holidays.Items.Add(new HolidayItem(d));
            loading = false;
        }

        sealed class HolidayItem
        {
            public readonly DateTime Date;
            public HolidayItem(DateTime d) { Date = d; }
            public override string ToString() { return Date.ToString("d MMMM yyyy dddd", Tr.Culture); }
        }

        void OnPick(int day)
        {
            if (loading) return;
            var ch = combos[day].SelectedItem as Choice;
            app.Config.DayAssignments[day] = ch == null || ch.Program == null ? (Guid?)null : ch.Program.Id;
            app.Commit();
        }

        void CopyDay(int source, int from, int to)
        {
            var id = app.Config.DayAssignments[source];
            for (int i = from; i <= to; i++) app.Config.DayAssignments[i] = id;
            app.Commit();
        }

        void AddHoliday()
        {
            var d = picker.Value.Date;
            if (app.Config.Holidays.Contains(d)) { MessageBox.Show(FindForm(), "Bu tarih zaten listede.", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            app.Config.Holidays.Add(d);
            app.Commit();
        }

        void RemoveHoliday()
        {
            var h = holidays.SelectedItem as HolidayItem;
            if (h == null) return;
            app.Config.Holidays.Remove(h.Date);
            app.Commit();
        }
    }

    // ---------------------------------------------------------------- Ayarlar
    sealed class SettingsTab : UserControl
    {
        readonly BellApp app;
        readonly Dictionary<BellType, TextBox> soundBoxes = new Dictionary<BellType, TextBox>();
        readonly TrackBar volume = new TrackBar { Minimum = 0, Maximum = 100, TickFrequency = 10, Width = 320, AutoSize = false, Height = 40 };
        readonly Label volumeText = new Label { AutoSize = true, Margin = new Padding(3, 8, 3, 3) };
        readonly NumericUpDown maxSec = new NumericUpDown { Minimum = 0, Maximum = 600, Width = 80 };
        readonly CheckBox startWin = new CheckBox { Text = "Windows açılınca otomatik başlat (tepside)", AutoSize = true };
        readonly CheckBox noSleep = new CheckBox { Text = "Bilgisayarın uykuya geçmesini engelle (ekran kapanabilir)", AutoSize = true };
        readonly Timer volumeSave = new Timer { Interval = 400 };
        bool loading;

        public SettingsTab(BellApp app)
        {
            this.app = app;
            var g = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Top };
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            g.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            foreach (BellType t in Enum.GetValues(typeof(BellType)))
            {
                var type = t;
                var tb = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3) };
                soundBoxes[t] = tb;
                var btns = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
                btns.Controls.Add(UI.Btn("Gözat...", (s, e) =>
                {
                    var p = UI.BrowseSound(FindForm(), tb.Text);
                    if (p != null) { app.SetDefaultSound(type, p); app.Commit(); }
                }));
                btns.Controls.Add(UI.Btn("Dinle", (s, e) => UI.Preview(app, tb.Text)));
                btns.Controls.Add(UI.Btn("Varsayılana dön", (s, e) => { app.SetDefaultSound(type, AppPaths.DefaultSoundPath(type)); app.Commit(); }));
                g.Controls.Add(UI.Lbl(Tr.TypeName(t) + " zili sesi:"));
                g.Controls.Add(tb); g.Controls.Add(btns);
            }

            g.Controls.Add(UI.Lbl("Ses düzeyi:"));
            var vol = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            vol.Controls.Add(volume); vol.Controls.Add(volumeText);
            g.Controls.Add(vol); g.SetColumnSpan(vol, 2);

            g.Controls.Add(UI.Lbl("En fazla çalma süresi:"));
            var ms = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) };
            ms.Controls.Add(maxSec); ms.Controls.Add(new Label { Text = "saniye (0 = sesin tamamı çalınır)", AutoSize = true, Margin = new Padding(3, 8, 3, 3) });
            g.Controls.Add(ms); g.SetColumnSpan(ms, 2);

            g.Controls.Add(new Label { AutoSize = true });
            g.Controls.Add(startWin); g.SetColumnSpan(startWin, 2);
            g.Controls.Add(new Label { AutoSize = true });
            g.Controls.Add(noSleep); g.SetColumnSpan(noSleep, 2);

            g.Controls.Add(new Label { AutoSize = true });
            var tools = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
            tools.Controls.Add(UI.Btn("Günlüğü Aç", (s, e) => OpenPath(AppPaths.LogFile, false)));
            tools.Controls.Add(UI.Btn("Ayar Klasörünü Aç", (s, e) => OpenPath(AppPaths.Dir, true)));
            g.Controls.Add(tools); g.SetColumnSpan(tools, 2);
            Controls.Add(g);

            volume.ValueChanged += (s, e) => { volumeText.Text = "%" + volume.Value; if (!loading) { app.Config.Volume = volume.Value; volumeSave.Stop(); volumeSave.Start(); } };
            volumeSave.Tick += (s, e) => { volumeSave.Stop(); app.Commit(); };
            maxSec.ValueChanged += (s, e) => { if (!loading) { app.Config.MaxPlaySeconds = (int)maxSec.Value; app.Commit(); } };
            startWin.CheckedChanged += (s, e) => { if (!loading) { app.Config.StartWithWindows = startWin.Checked; app.Commit(); } };
            noSleep.CheckedChanged += (s, e) => { if (!loading) { app.Config.PreventSleep = noSleep.Checked; app.Commit(); } };
            app.ConfigChanged += (s, e) => Reload();
            Reload();
        }

        void Reload()
        {
            if (volumeSave.Enabled) return;   // kullanıcı çubuğu sürüklerken üzerine yazma
            loading = true;
            var c = app.Config;
            soundBoxes[BellType.Ogrenci].Text = c.StudentSound;
            soundBoxes[BellType.Ogretmen].Text = c.TeacherSound;
            soundBoxes[BellType.Cikis].Text = c.ExitSound;
            volume.Value = Math.Max(0, Math.Min(100, c.Volume));
            volumeText.Text = "%" + volume.Value;
            maxSec.Value = Math.Max(0, Math.Min(600, c.MaxPlaySeconds));
            startWin.Checked = c.StartWithWindows;
            noSleep.Checked = c.PreventSleep;
            loading = false;
        }

        void OpenPath(string path, bool folder)
        {
            try
            {
                if (!folder && !File.Exists(path)) { MessageBox.Show(FindForm(), "Günlük dosyası henüz oluşmadı (hiç zil çalmamış).", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
                if (folder) Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex) { MessageBox.Show(FindForm(), "Açılamadı: " + ex.Message, "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
