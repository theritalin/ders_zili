using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using OkulZili.Core;

namespace OkulZili
{
    static class UI
    {
        public static Button Btn(string text, EventHandler click)
        {
            var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(8, 3, 8, 3), Margin = new Padding(3), UseVisualStyleBackColor = true };
            if (click != null) b.Click += click;
            return b;
        }

        public static Label Lbl(string text)
        {
            return new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 6, 6) };
        }

        public static Form Dialog(string title)
        {
            return new Form
            {
                Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Font = new Font("Segoe UI", 9.75f), Padding = new Padding(12)
            };
        }

        public static TableLayoutPanel Grid(int cols)
        {
            var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = cols, Dock = DockStyle.Fill };
            for (int i = 0; i < cols; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            return t;
        }

        public static FlowLayoutPanel OkCancel(Form f, Func<bool> validate)
        {
            var ok = Btn("Tamam", null); var cancel = Btn("İptal", null);
            ok.MinimumSize = cancel.MinimumSize = new Size(90, 0);
            ok.Click += (s, e) => { if (validate == null || validate()) { f.DialogResult = DialogResult.OK; f.Close(); } };
            cancel.DialogResult = DialogResult.Cancel;
            f.AcceptButton = ok; f.CancelButton = cancel;
            return new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 10, 0, 0), Controls = { ok, cancel } };
        }

        public static string BrowseSound(IWin32Window owner, string current)
        {
            using (var d = new OpenFileDialog
            {
                Title = "Ses dosyası seç",
                Filter = "Ses dosyaları (*.wav;*.mp3)|*.wav;*.mp3|Tüm dosyalar (*.*)|*.*",
                CheckFileExists = true
            })
            {
                try { if (!string.IsNullOrEmpty(current) && File.Exists(current)) d.InitialDirectory = Path.GetDirectoryName(current); } catch { }
                return d.ShowDialog(owner) == DialogResult.OK ? d.FileName : null;
            }
        }

        public static void Preview(BellApp app, string path)
        {
            var err = Audio.Play(path, app.Config.Volume, 10);
            if (err != null) MessageBox.Show(err, "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    static class TextPrompt
    {
        public static string Ask(IWin32Window owner, string title, string label, string initial)
        {
            using (var f = UI.Dialog(title))
            {
                var tb = new TextBox { Text = initial ?? "", Width = 300, Margin = new Padding(3, 3, 3, 3) };
                var g = UI.Grid(1);
                g.Controls.Add(UI.Lbl(label)); g.Controls.Add(tb);
                string result = null;
                g.Controls.Add(UI.OkCancel(f, () =>
                {
                    if (string.IsNullOrWhiteSpace(tb.Text)) { MessageBox.Show(f, "Ad boş olamaz.", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Information); return false; }
                    result = tb.Text.Trim(); return true;
                }));
                f.Controls.Add(g);
                f.Shown += (s, e) => { tb.SelectAll(); tb.Focus(); };
                return f.ShowDialog(owner) == DialogResult.OK ? result : null;
            }
        }
    }

    /// <summary>Zil ekleme/düzenleme penceresi.</summary>
    sealed class BellEditDialog : Form
    {
        readonly BellApp app;
        readonly List<BellEntry> others;
        readonly DateTimePicker time = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 80 };
        readonly ComboBox type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        readonly TextBox label = new TextBox { Width = 260 };
        readonly TextBox sound = new TextBox { Width = 260 };
        readonly CheckBox enabled = new CheckBox { Text = "Etkin", AutoSize = true, Checked = true };
        public BellEntry Result { get; private set; }

        public BellEditDialog(BellApp app, BellEntry entry, IEnumerable<BellEntry> others, string title)
        {
            this.app = app; this.others = others.ToList();
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font("Segoe UI", 9.75f); Padding = new Padding(12);

            foreach (BellType t in Enum.GetValues(typeof(BellType))) type.Items.Add(Tr.TypeName(t) + " zili");
            time.Value = DateTime.Today + entry.Time;
            type.SelectedIndex = (int)entry.Type;
            label.Text = entry.Label; sound.Text = entry.SoundFile; enabled.Checked = entry.Enabled;

            var browse = UI.Btn("Gözat...", (s, e) => { var p = UI.BrowseSound(this, sound.Text); if (p != null) sound.Text = p; });
            var listen = UI.Btn("Dinle", (s, e) => UI.Preview(app, string.IsNullOrWhiteSpace(sound.Text) ? app.Config.DefaultSoundFor((BellType)type.SelectedIndex) : sound.Text));
            var soundRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0), Controls = { sound, browse, listen } };
            sound.Margin = new Padding(3, 5, 3, 3);

            var g = UI.Grid(2);
            g.Controls.Add(UI.Lbl("Saat:")); g.Controls.Add(time);
            g.Controls.Add(UI.Lbl("Tür:")); g.Controls.Add(type);
            g.Controls.Add(UI.Lbl("Açıklama:")); g.Controls.Add(label);
            g.Controls.Add(UI.Lbl("Ses dosyası:")); g.Controls.Add(soundRow);
            g.Controls.Add(new Label { AutoSize = true });
            g.Controls.Add(new Label { Text = "Boş bırakırsanız türün varsayılan sesi çalar.", AutoSize = true, ForeColor = SystemColors.GrayText });
            g.Controls.Add(new Label { AutoSize = true }); g.Controls.Add(enabled);
            var ok = UI.OkCancel(this, ValidateInput);
            g.Controls.Add(new Label { AutoSize = true }); g.Controls.Add(ok);
            Controls.Add(g);
            FormClosed += (s, e) => Audio.Stop();
        }

        bool ValidateInput()
        {
            var t = time.Value.TimeOfDay;
            t = new TimeSpan(t.Hours, t.Minutes, 0);
            if (others.Any(o => o.Time == t))
            {
                var r = MessageBox.Show(this, "Bu programda " + Tr.Hm(t) + " saatinde başka bir zil zaten var.\nAynı anda birden çok zil düşerse yalnızca sonuncusu çalar.\n\nYine de kaydedilsin mi?",
                    "Aynı saatte zil", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) return false;
            }
            Result = new BellEntry { Time = t, Type = (BellType)type.SelectedIndex, Label = label.Text.Trim(), SoundFile = sound.Text.Trim(), Enabled = enabled.Checked };
            return true;
        }
    }

    /// <summary>Ders programı üreteci penceresi.</summary>
    sealed class GeneratorDialog : Form
    {
        readonly DateTimePicker start = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 80 };
        readonly NumericUpDown lesson = new NumericUpDown { Minimum = 5, Maximum = 180, Value = 40, Width = 70 };
        readonly NumericUpDown brk = new NumericUpDown { Minimum = 0, Maximum = 120, Value = 10, Width = 70 };
        readonly NumericUpDown count = new NumericUpDown { Minimum = 1, Maximum = 20, Value = 10, Width = 70 };
        readonly NumericUpDown lead = new NumericUpDown { Minimum = 0, Maximum = 30, Value = 2, Width = 70 };
        readonly CheckBox lunch = new CheckBox { Text = "Öğle arası var", AutoSize = true };
        readonly NumericUpDown lunchAfter = new NumericUpDown { Minimum = 1, Maximum = 20, Value = 4, Width = 70 };
        readonly NumericUpDown lunchMin = new NumericUpDown { Minimum = 1, Maximum = 180, Value = 40, Width = 70 };
        public ScheduleOptions Result { get; private set; }

        public GeneratorDialog()
        {
            Text = "Ders Programı Oluştur"; FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Font = new Font("Segoe UI", 9.75f); Padding = new Padding(12);
            start.Value = DateTime.Today.AddHours(8).AddMinutes(30);
            lunchAfter.Enabled = lunchMin.Enabled = false;
            lunch.CheckedChanged += (s, e) => lunchAfter.Enabled = lunchMin.Enabled = lunch.Checked;

            var g = UI.Grid(3);
            Action<string, Control, string> row = (l, c, unit) => { g.Controls.Add(UI.Lbl(l)); g.Controls.Add(c); g.Controls.Add(UI.Lbl(unit)); };
            row("İlk ders başlangıcı:", start, "");
            row("Ders süresi:", lesson, "dakika");
            row("Teneffüs süresi:", brk, "dakika");
            row("Ders sayısı:", count, "");
            row("Öğrenci zili ders başından:", lead, "dakika önce");
            g.Controls.Add(lunch); g.SetColumnSpan(lunch, 3);
            row("   Öğle arası şu dersten sonra:", lunchAfter, ". ders");
            row("   Öğle arası süresi:", lunchMin, "dakika");
            var hint = new Label { Text = "Öğrenci zili ders başından önce, öğretmen zili ders başında, çıkış zili ders sonunda çalar.\nÖğle arası, o dersten sonraki teneffüsün yerine geçer.", AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(420, 0), Margin = new Padding(3, 8, 3, 3) };
            g.Controls.Add(hint); g.SetColumnSpan(hint, 3);
            var ok = UI.OkCancel(this, ValidateInput);
            g.Controls.Add(ok); g.SetColumnSpan(ok, 3);
            Controls.Add(g);
        }

        bool ValidateInput()
        {
            var o = new ScheduleOptions
            {
                FirstLessonStart = new TimeSpan(start.Value.Hour, start.Value.Minute, 0),
                LessonMinutes = (int)lesson.Value, BreakMinutes = (int)brk.Value, LessonCount = (int)count.Value,
                StudentLeadMinutes = (int)lead.Value,
                LunchAfterLesson = lunch.Checked ? (int)lunchAfter.Value : 0, LunchMinutes = (int)lunchMin.Value
            };
            var list = ScheduleGenerator.Generate(o);
            if (list.Max(e => e.Time) >= TimeSpan.FromHours(24))
            {
                MessageBox.Show(this, "Bu ayarlarla son zil gece yarısından sonraya düşüyor. Lütfen süreleri küçültün.", "Okul Zili", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            Result = o;
            return true;
        }
    }
}
