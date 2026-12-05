using System;
using System.Collections.Generic;
using System.Linq;

namespace OkulZili.Core
{
    public class NextBellInfo
    {
        public DateTime When { get; set; }
        public BellEntry Entry { get; set; }
        public string ProgramName { get; set; }
    }

    public static class BellScheduler
    {
        /// <summary>Bu kadar saniyeden eski bir zil (uykudan uyanma vb.) çalınmaz.</summary>
        public const int MissedToleranceSeconds = 90;

        public static DayProgram GetProgramFor(BellConfig cfg, DayOfWeek day)
        {
            return cfg.FindProgram(cfg.GetAssignment(day));
        }

        public static bool IsHoliday(BellConfig cfg, DateTime date)
        {
            return cfg.Holidays.Any(h => h.Date == date.Date);
        }

        /// <summary>Zamanı (lastCheck, now] aralığına düşen çalınacak ziller, zamana göre sıralı.</summary>
        public static IList<BellEntry> GetDueBells(BellConfig cfg, DateTime lastCheck, DateTime now)
        {
            var empty = new List<BellEntry>();
            if (cfg.Muted || now <= lastCheck) return empty;
            var found = new List<KeyValuePair<DateTime, BellEntry>>();
            for (var day = lastCheck.Date; day <= now.Date; day = day.AddDays(1))
            {
                if (IsHoliday(cfg, day)) continue;
                var prog = GetProgramFor(cfg, day.DayOfWeek);
                if (prog == null) continue;
                foreach (var e in prog.Entries)
                {
                    if (!e.Enabled) continue;
                    var t = day + e.Time;
                    if (t > lastCheck && t <= now && (now - t).TotalSeconds <= MissedToleranceSeconds)
                        found.Add(new KeyValuePair<DateTime, BellEntry>(t, e));
                }
            }
            return found.Select((kv, i) => new { kv, i }).OrderBy(x => x.kv.Key).ThenBy(x => x.i)
                        .Select(x => x.kv.Value).ToList();
        }

        /// <summary>Saat geri adımı bu süreden küçükse (NTP ayarı) son kontrol zamanı geri çekilmez.</summary>
        public static readonly TimeSpan SmallBackStep = TimeSpan.FromMinutes(2);

        /// <summary>Sonraki "son kontrol" zamanı: küçük geri adımda eskisi korunur (aynı zil iki kez çalmasın), diğer durumda now.</summary>
        public static DateTime NextLastCheck(DateTime last, DateTime now)
        {
            return (now < last && last - now <= SmallBackStep) ? last : now;
        }

        /// <summary>Şimdiden sonraki ilk zil (en çok 7 gün ileri). Susturma dikkate alınmaz.</summary>
        public static NextBellInfo NextBell(BellConfig cfg, DateTime now)
        {
            for (int d = 0; d <= 7; d++)
            {
                var day = now.Date.AddDays(d);
                if (IsHoliday(cfg, day)) continue;
                var prog = GetProgramFor(cfg, day.DayOfWeek);
                if (prog == null) continue;
                BellEntry best = null; DateTime bestTime = DateTime.MaxValue;
                foreach (var e in prog.Entries)
                {
                    if (!e.Enabled) continue;
                    var t = day + e.Time;
                    if (t > now && t < bestTime) { best = e; bestTime = t; }
                }
                if (best != null) return new NextBellInfo { When = bestTime, Entry = best, ProgramName = prog.Name };
            }
            return null;
        }
    }
}
