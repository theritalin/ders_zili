using System;
using System.Linq;
using OkulZili.Core;
using Xunit;

namespace OkulZili.Tests
{
    public class SchedulerTests
    {
        // 2025-01-06 Pazartesi
        static readonly DateTime Mon = new DateTime(2025, 1, 6);

        static BellConfig Make(params BellEntry[] entries)
        {
            var cfg = new BellConfig();
            var p = new DayProgram { Name = "Test" };
            p.Entries.AddRange(entries);
            cfg.Programs.Add(p);
            for (int i = 0; i < 7; i++) cfg.DayAssignments[i] = p.Id;
            return cfg;
        }

        static BellEntry E(int h, int m, string label = "x", BellType t = BellType.Ogretmen)
        {
            return new BellEntry(new TimeSpan(h, m, 0), t, label);
        }

        [Fact]
        public void NormalTetik()
        {
            var cfg = Make(E(9, 0, "a"));
            var due = BellScheduler.GetDueBells(cfg, Mon.AddHours(8).AddMinutes(59).AddSeconds(59), Mon.AddHours(9).AddSeconds(1));
            Assert.Single(due);
            Assert.Equal("a", due[0].Label);
        }

        [Fact]
        public void AyniZilIkiKezCalmaz()
        {
            var cfg = Make(E(9, 0));
            var t0 = Mon.AddHours(8).AddMinutes(59).AddSeconds(59);
            var t1 = Mon.AddHours(9).AddMilliseconds(300);
            var t2 = t1.AddMilliseconds(500);
            Assert.Single(BellScheduler.GetDueBells(cfg, t0, t1));
            Assert.Empty(BellScheduler.GetDueBells(cfg, t1, t2));
        }

        [Fact]
        public void TamSinirdaDahil()
        {
            var cfg = Make(E(9, 0));
            Assert.Single(BellScheduler.GetDueBells(cfg, Mon.AddHours(8).AddMinutes(59), Mon.AddHours(9)));
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(9), Mon.AddHours(9).AddSeconds(1)));
        }

        [Fact]
        public void DoksanSaniyedenEskiZilCalmaz()
        {
            var cfg = Make(E(9, 0));
            // Bilgisayar uykudan 9:05'te uyandı
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(8).AddMinutes(30), Mon.AddHours(9).AddMinutes(5)));
            // 90 sn sınırı: tam 90 sn çalar, 91 sn çalmaz
            Assert.Single(BellScheduler.GetDueBells(cfg, Mon.AddHours(8), Mon.AddHours(9).AddSeconds(90)));
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(8), Mon.AddHours(9).AddSeconds(91)));
        }

        [Fact]
        public void GeceYarisiGecisi()
        {
            var cfg = Make(E(0, 0, "gece"), E(23, 59, "son"));
            var due = BellScheduler.GetDueBells(cfg, Mon.AddHours(23).AddMinutes(59).AddSeconds(59), Mon.AddDays(1).AddSeconds(1));
            Assert.Single(due);
            Assert.Equal("gece", due[0].Label);

            var due2 = BellScheduler.GetDueBells(cfg, Mon.AddHours(23).AddMinutes(58).AddSeconds(30), Mon.AddDays(1).AddSeconds(1));
            Assert.Equal(new[] { "son", "gece" }, due2.Select(d => d.Label).ToArray());
        }

        [Fact]
        public void GeceYarisiGecisindeOncekiGunTatilseYeniGunCalar()
        {
            var cfg = Make(E(0, 0, "gece"), E(23, 59, "son"));
            cfg.Holidays.Add(Mon);
            var due = BellScheduler.GetDueBells(cfg, Mon.AddHours(23).AddMinutes(59).AddSeconds(59), Mon.AddDays(1).AddSeconds(1));
            Assert.Equal("gece", Assert.Single(due).Label);
        }

        [Fact]
        public void TatilGunuCalmaz()
        {
            var cfg = Make(E(9, 0));
            cfg.Holidays.Add(Mon.AddHours(15)); // saat kısmı yok sayılır
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(8), Mon.AddHours(9).AddSeconds(1)));
        }

        [Fact]
        public void AtanmamisGunCalmaz()
        {
            var cfg = Make(E(9, 0));
            cfg.SetAssignment(DayOfWeek.Monday, null);
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(8), Mon.AddHours(9).AddSeconds(1)));
        }

        [Fact]
        public void SusturulmusCalmaz()
        {
            var cfg = Make(E(9, 0));
            cfg.Muted = true;
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(8), Mon.AddHours(9).AddSeconds(1)));
        }

        [Fact]
        public void EtkinOlmayanCalmaz()
        {
            var e = E(9, 0); e.Enabled = false;
            var cfg = Make(e);
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(8), Mon.AddHours(9).AddSeconds(1)));
        }

        [Fact]
        public void GunlereGoreFarkliProgram()
        {
            var cfg = Make(E(9, 0, "hi"));
            var cts = new DayProgram { Name = "Cumartesi" };
            cts.Entries.Add(E(10, 0, "cts"));
            cfg.Programs.Add(cts);
            cfg.SetAssignment(DayOfWeek.Saturday, cts.Id);
            var sat = new DateTime(2025, 1, 11);
            var due = BellScheduler.GetDueBells(cfg, sat.AddHours(8), sat.AddHours(10).AddSeconds(1));
            Assert.Equal("cts", Assert.Single(due).Label);
        }

        [Fact]
        public void SistemSaatiGeriAlinirsaBosDoner()
        {
            var cfg = Make(E(9, 0));
            Assert.Empty(BellScheduler.GetDueBells(cfg, Mon.AddHours(10), Mon.AddHours(9)));
        }

        [Fact]
        public void NextBell_AyniGun()
        {
            var cfg = Make(E(9, 0, "a"), E(11, 0, "b"));
            var n = BellScheduler.NextBell(cfg, Mon.AddHours(9).AddMinutes(30));
            Assert.Equal("b", n.Entry.Label);
            Assert.Equal(Mon.AddHours(11), n.When);
            Assert.Equal("Test", n.ProgramName);
        }

        [Fact]
        public void NextBell_ErtesiGun()
        {
            var cfg = Make(E(9, 0, "a"));
            var n = BellScheduler.NextBell(cfg, Mon.AddHours(12));
            Assert.Equal(Mon.AddDays(1).AddHours(9), n.When);
        }

        [Fact]
        public void NextBell_ZamanTamEsitseSonrakiGelir()
        {
            var cfg = Make(E(9, 0, "a"));
            Assert.Equal(Mon.AddDays(1).AddHours(9), BellScheduler.NextBell(cfg, Mon.AddHours(9)).When);
        }

        [Fact]
        public void NextBell_HaftaSonuBossaPazartesi()
        {
            var cfg = Make(E(9, 0, "a"));
            cfg.SetAssignment(DayOfWeek.Saturday, null);
            cfg.SetAssignment(DayOfWeek.Sunday, null);
            var sat = new DateTime(2025, 1, 11, 12, 0, 0);
            var n = BellScheduler.NextBell(cfg, sat);
            Assert.Equal(new DateTime(2025, 1, 13, 9, 0, 0), n.When);
        }

        [Fact]
        public void NextBell_TatilAtlanir_HicYoksaNull()
        {
            var cfg = Make(E(9, 0, "a"));
            cfg.Holidays.Add(Mon.AddDays(1));
            Assert.Equal(Mon.AddDays(2).AddHours(9), BellScheduler.NextBell(cfg, Mon.AddHours(12)).When);
            Assert.Null(BellScheduler.NextBell(new BellConfig(), Mon));
        }

        [Fact]
        public void ProgramSilinceAtananGunlerNullOlur()
        {
            var cfg = Make(E(9, 0));
            cfg.RemoveProgram(cfg.Programs[0].Id);
            Assert.All(cfg.DayAssignments, a => Assert.Null(a));
            Assert.Null(BellScheduler.GetProgramFor(cfg, DayOfWeek.Monday));
        }

        [Fact]
        public void VarsayilanAyar()
        {
            var cfg = BellConfig.CreateDefault();
            Assert.Equal(2, cfg.Programs.Count);
            Assert.Equal("Hafta İçi", BellScheduler.GetProgramFor(cfg, DayOfWeek.Friday).Name);
            Assert.Null(BellScheduler.GetProgramFor(cfg, DayOfWeek.Saturday));
            Assert.Null(BellScheduler.GetProgramFor(cfg, DayOfWeek.Sunday));
            Assert.Equal(21, cfg.Programs[0].Entries.Count);
            Assert.Empty(cfg.Programs[1].Entries);
        }
    }
}

namespace OkulZili.Tests
{
    public class LastCheckTests
    {
        [Fact]
        public void KucukGeriAdimdaSonKontrolKorunur()
        {
            var last = new DateTime(2025, 1, 6, 9, 0, 1);
            Assert.Equal(last, BellScheduler.NextLastCheck(last, last.AddSeconds(-3)));
            Assert.Equal(last, BellScheduler.NextLastCheck(last, last.AddMinutes(-2)));
        }

        [Fact]
        public void BuyukGeriAdimdaVeNormalIlerlemedeNowAlinir()
        {
            var last = new DateTime(2025, 1, 6, 9, 0, 1);
            var back = last.AddMinutes(-30);
            Assert.Equal(back, BellScheduler.NextLastCheck(last, back));
            Assert.Equal(last.AddSeconds(1), BellScheduler.NextLastCheck(last, last.AddSeconds(1)));
        }

        [Fact]
        public void NtpGeriAdimiAyniZiliIkinciKezCaldirmaz()
        {
            var cfg = BellConfig.CreateDefault();
            cfg.Programs[0].Entries.Clear();
            cfg.Programs[0].Entries.Add(new BellEntry(new TimeSpan(9, 0, 0), BellType.Ogretmen, "x"));
            var day = new DateTime(2025, 1, 6);
            var last = day.AddHours(8).AddMinutes(59).AddSeconds(59);
            var t1 = day.AddHours(9).AddSeconds(1);
            Assert.Single(BellScheduler.GetDueBells(cfg, last, t1));
            last = BellScheduler.NextLastCheck(last, t1);
            var t2 = t1.AddSeconds(-4);
            Assert.Empty(BellScheduler.GetDueBells(cfg, last, t2));
            last = BellScheduler.NextLastCheck(last, t2);
            Assert.Empty(BellScheduler.GetDueBells(cfg, last, t1.AddSeconds(1)));
        }
    }
}
