using System;
using System.IO;
using System.Linq;
using OkulZili.Core;
using Xunit;

namespace OkulZili.Tests
{
    public class GeneratorTests
    {
        static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }

        [Fact]
        public void VarsayilanSaatler()
        {
            var l = ScheduleGenerator.Generate(new ScheduleOptions { FirstLessonStart = T(8, 30), LessonMinutes = 40, BreakMinutes = 10, LessonCount = 7 });
            Assert.Equal(21, l.Count);
            Assert.Equal((T(8, 28), BellType.Ogrenci, "1. Ders"), (l[0].Time, l[0].Type, l[0].Label));
            Assert.Equal((T(8, 30), BellType.Ogretmen, "1. Ders"), (l[1].Time, l[1].Type, l[1].Label));
            Assert.Equal((T(9, 10), BellType.Cikis, "1. Ders"), (l[2].Time, l[2].Type, l[2].Label));
            Assert.Equal(T(9, 18), l[3].Time);   // 2. ders öğrenci zili (9:20 - 2)
            Assert.Equal(T(9, 20), l[4].Time);
            // 7. ders: başlangıç 8:30 + 6*50 = 13:30, bitiş 14:10
            Assert.Equal(T(14, 10), l[20].Time);
            Assert.Equal("7. Ders", l[20].Label);
            Assert.Equal(l.OrderBy(e => e.Time).Select(e => e.Time), l.Select(e => e.Time));
        }

        [Fact]
        public void OgleArasiDahil()
        {
            var l = ScheduleGenerator.Generate(new ScheduleOptions
            {
                FirstLessonStart = T(8, 30), LessonMinutes = 40, BreakMinutes = 10, LessonCount = 6,
                LunchAfterLesson = 4, LunchMinutes = 40
            });
            // 4. ders 11:00-11:40; öğle arası 40 dk -> 5. ders 12:20
            var d4 = l.Where(e => e.Label == "4. Ders").ToList();
            Assert.Equal(T(11, 40), d4.Single(e => e.Type == BellType.Cikis).Time);
            var d5 = l.Where(e => e.Label == "5. Ders").ToList();
            Assert.Equal(T(12, 18), d5.Single(e => e.Type == BellType.Ogrenci).Time);
            Assert.Equal(T(12, 20), d5.Single(e => e.Type == BellType.Ogretmen).Time);
            Assert.Equal(T(13, 0), d5.Single(e => e.Type == BellType.Cikis).Time);
            // 6. ders 13:10-13:50
            Assert.Equal(T(13, 50), l.Last().Time);
        }

        [Fact]
        public void OgrenciZiliOzelOnce()
        {
            var l = ScheduleGenerator.Generate(new ScheduleOptions { FirstLessonStart = T(9, 0), LessonCount = 1, StudentLeadMinutes = 5 });
            Assert.Equal(T(8, 55), l[0].Time);
        }

        [Fact]
        public void TeneffusOnlayinOgrenciZiliCikisleCakisirsaOgrenciSonra()
        {
            var l = ScheduleGenerator.Generate(new ScheduleOptions { FirstLessonStart = T(9, 0), LessonMinutes = 40, BreakMinutes = 2, LessonCount = 2, StudentLeadMinutes = 2 });
            var same = l.Where(e => e.Time == T(9, 40)).ToList();
            Assert.Equal(new[] { BellType.Cikis, BellType.Ogrenci }, same.Select(e => e.Type).ToArray());
        }

        [Fact]
        public void GecersizParametre()
        {
            Assert.Throws<ArgumentException>(() => ScheduleGenerator.Generate(new ScheduleOptions { LessonCount = 0 }));
            Assert.Throws<ArgumentException>(() => ScheduleGenerator.Generate(new ScheduleOptions { LessonMinutes = 0 }));
        }
    }

    public class ConfigStoreTests : IDisposable
    {
        readonly string dir = Path.Combine(Path.GetTempPath(), "okulzili-test-" + Guid.NewGuid().ToString("N"));
        public ConfigStoreTests() { Directory.CreateDirectory(dir); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch { } }

        [Fact]
        public void GidisDonus()
        {
            var path = Path.Combine(dir, "alt", "ayarlar.xml");
            var cfg = BellConfig.CreateDefault();
            var prog = new DayProgram { Name = "Cumartesi Özel ğüşıöçĞÜŞİÖÇ" };
            prog.Entries.Add(new BellEntry(new TimeSpan(10, 5, 0), BellType.Cikis, "Çıkış şöleni") { SoundFile = @"C:\Sesler\zil.mp3", Enabled = false });
            cfg.Programs.Add(prog);
            cfg.SetAssignment(DayOfWeek.Saturday, prog.Id);
            cfg.Holidays.Add(new DateTime(2025, 4, 23));
            cfg.Volume = 55; cfg.MaxPlaySeconds = 7; cfg.Muted = true; cfg.StartWithWindows = false; cfg.PreventSleep = false;
            cfg.StudentSound = @"C:\a.wav";

            var store = new ConfigStore(path);
            store.Save(cfg);
            Assert.False(File.Exists(path + ".tmp"));
            var back = new ConfigStore(path).Load();

            Assert.Equal(3, back.Programs.Count);
            var p = back.Programs[2];
            Assert.Equal(prog.Id, p.Id);
            Assert.Equal("Cumartesi Özel ğüşıöçĞÜŞİÖÇ", p.Name);
            var e = p.Entries.Single();
            Assert.Equal(new TimeSpan(10, 5, 0), e.Time);
            Assert.Equal(BellType.Cikis, e.Type);
            Assert.Equal("Çıkış şöleni", e.Label);
            Assert.Equal(@"C:\Sesler\zil.mp3", e.SoundFile);
            Assert.False(e.Enabled);
            Assert.Equal(prog.Id, back.GetAssignment(DayOfWeek.Saturday));
            Assert.Null(back.GetAssignment(DayOfWeek.Sunday));
            Assert.Equal(cfg.Programs[0].Id, back.GetAssignment(DayOfWeek.Monday));
            Assert.Equal(new DateTime(2025, 4, 23), Assert.Single(back.Holidays));
            Assert.Equal(55, back.Volume); Assert.Equal(7, back.MaxPlaySeconds);
            Assert.True(back.Muted); Assert.False(back.StartWithWindows); Assert.False(back.PreventSleep);
            Assert.Equal(@"C:\a.wav", back.StudentSound);
            Assert.Equal(21, back.Programs[0].Entries.Count);
        }

        [Fact]
        public void ZamanXmldeHHmmMetni()
        {
            var path = Path.Combine(dir, "a.xml");
            new ConfigStore(path).Save(BellConfig.CreateDefault());
            Assert.Contains("<Time>08:28</Time>", File.ReadAllText(path));
        }

        [Fact]
        public void UstUsteKayitDosyayiDegistirir()
        {
            var path = Path.Combine(dir, "a.xml");
            var store = new ConfigStore(path);
            var cfg = BellConfig.CreateDefault();
            store.Save(cfg);
            cfg.Volume = 12;
            store.Save(cfg);
            Assert.Equal(12, new ConfigStore(path).Load().Volume);
            Assert.Equal(new[] { "a.xml" }, Directory.GetFiles(dir).Select(Path.GetFileName).ToArray());
        }

        [Fact]
        public void DosyaYoksaVarsayilanVeIlkCalistirma()
        {
            var store = new ConfigStore(Path.Combine(dir, "yok.xml"));
            var cfg = store.Load();
            Assert.True(store.IsFirstRun);
            Assert.Null(store.LoadWarning);
            Assert.Equal(2, cfg.Programs.Count);
        }

        [Theory]
        [InlineData("<BellConfig><Programs><DayProgram><Name>x")]
        [InlineData("tamamen bozuk")]
        [InlineData("<BellConfig><Programs><DayProgram><Entries><BellEntry><Time>saat</Time></BellEntry></Entries></DayProgram></Programs></BellConfig>")]
        public void BozukDosyaYedeklenirVarsayilanAcilirUyariVerir(string content)
        {
            var path = Path.Combine(dir, "ayarlar.xml");
            File.WriteAllText(path, content);
            var store = new ConfigStore(path);
            var cfg = store.Load();
            Assert.NotNull(store.LoadWarning);
            Assert.Contains("yedeklendi", store.LoadWarning);
            Assert.Equal(2, cfg.Programs.Count);
            Assert.False(File.Exists(path));
            var backup = Directory.GetFiles(dir, "ayarlar.xml.bozuk-*").Single();
            Assert.Equal(content, File.ReadAllText(backup));
        }
    }

    public class SynthTests
    {
        static readonly BellType[] Types = { BellType.Ogrenci, BellType.Ogretmen, BellType.Cikis };

        static short[] Samples(byte[] wav)
        {
            var s = new short[(wav.Length - 44) / 2];
            Buffer.BlockCopy(wav, 44, s, 0, s.Length * 2);
            return s;
        }

        [Fact]
        public void GecerliRiffBasligi()
        {
            foreach (var t in Types)
            {
                var w = BellSoundSynth.Create(t);
                Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(w, 0, 4));
                Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(w, 8, 4));
                Assert.Equal("fmt ", System.Text.Encoding.ASCII.GetString(w, 12, 4));
                Assert.Equal("data", System.Text.Encoding.ASCII.GetString(w, 36, 4));
                Assert.Equal(w.Length - 8, BitConverter.ToInt32(w, 4));
                Assert.Equal(w.Length - 44, BitConverter.ToInt32(w, 40));
                Assert.Equal(1, BitConverter.ToInt16(w, 20));      // PCM
                Assert.Equal(1, BitConverter.ToInt16(w, 22));      // mono
                Assert.Equal(44100, BitConverter.ToInt32(w, 24));
                Assert.Equal(88200, BitConverter.ToInt32(w, 28));
                Assert.Equal(16, BitConverter.ToInt16(w, 34));
            }
        }

        [Theory]
        [InlineData(BellType.Ogrenci, 4.0)]
        [InlineData(BellType.Ogretmen, 3.0)]
        [InlineData(BellType.Cikis, 5.0)]
        public void SureTepeVeUclar(BellType t, double seconds)
        {
            var s = Samples(BellSoundSynth.Create(t));
            Assert.InRange(s.Length / 44100.0, seconds - 0.2, seconds + 0.2);
            int peak = s.Max(x => Math.Abs((int)x));
            Assert.InRange(peak / 32768.0, 0.3, 0.9);
            Assert.True(Math.Abs((int)s[0]) < 300);
            Assert.True(Math.Abs((int)s[s.Length - 1]) < 300);
            Assert.True(s.Take(64).All(x => Math.Abs(x) < 3000));
        }

        [Fact]
        public void UcSesBirbirindenFarkli()
        {
            var a = BellSoundSynth.Create(BellType.Ogrenci);
            var b = BellSoundSynth.Create(BellType.Ogretmen);
            var c = BellSoundSynth.Create(BellType.Cikis);
            Assert.False(a.SequenceEqual(b));
            Assert.False(a.SequenceEqual(c));
            Assert.False(b.SequenceEqual(c));
            Assert.NotEqual(a.Length, b.Length);
            Assert.NotEqual(a.Length, c.Length);
        }

        [Fact]
        public void IsteBaglaDosyayaYaz()
        {
            var dir = Environment.GetEnvironmentVariable("OKULZILI_SES_DIR");
            if (string.IsNullOrEmpty(dir)) return;
            Directory.CreateDirectory(dir);
            foreach (var t in Types)
            {
                var w = BellSoundSynth.Create(t);
                File.WriteAllBytes(Path.Combine(dir, t.ToString().ToLowerInvariant() + ".wav"), w);
                var s = Samples(w);
                Console.WriteLine("{0}: {1:F2} sn, tepe {2:F3}", t, s.Length / 44100.0, s.Max(x => Math.Abs((int)x)) / 32768.0);
            }
        }
    }
}
