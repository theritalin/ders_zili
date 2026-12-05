using System;
using System.Collections.Generic;
using System.Linq;

namespace OkulZili.Core
{
    public class ScheduleOptions
    {
        public TimeSpan FirstLessonStart { get; set; } = new TimeSpan(8, 30, 0);
        public int LessonMinutes { get; set; } = 40;
        public int BreakMinutes { get; set; } = 10;
        public int LessonCount { get; set; } = 10;
        /// <summary>Öğrenci zili ders başından kaç dk önce çalar.</summary>
        public int StudentLeadMinutes { get; set; } = 2;
        /// <summary>Öğle arası hangi dersten sonra (0 = yok). O dersten sonraki teneffüs yerine geçer.</summary>
        public int LunchAfterLesson { get; set; }
        public int LunchMinutes { get; set; } = 40;
    }

    public static class ScheduleGenerator
    {
        public static List<BellEntry> Generate(ScheduleOptions o)
        {
            if (o == null) throw new ArgumentNullException("o");
            if (o.LessonMinutes <= 0) throw new ArgumentException("Ders süresi 0'dan büyük olmalı.");
            if (o.BreakMinutes < 0 || o.LunchMinutes < 0 || o.StudentLeadMinutes < 0) throw new ArgumentException("Süreler negatif olamaz.");
            if (o.LessonCount <= 0) throw new ArgumentException("Ders sayısı 0'dan büyük olmalı.");

            var list = new List<BellEntry>();
            var start = o.FirstLessonStart;
            for (int i = 1; i <= o.LessonCount; i++)
            {
                var end = start + TimeSpan.FromMinutes(o.LessonMinutes);
                string label = i + ". Ders";
                var student = start - TimeSpan.FromMinutes(o.StudentLeadMinutes);
                if (student < TimeSpan.Zero) student = TimeSpan.Zero;
                list.Add(new BellEntry(student, BellType.Ogrenci, label));
                list.Add(new BellEntry(start, BellType.Ogretmen, label));
                list.Add(new BellEntry(end, BellType.Cikis, label));
                int gap = (o.LunchAfterLesson == i) ? o.LunchMinutes : o.BreakMinutes;
                start = end + TimeSpan.FromMinutes(gap);
            }
            // Aynı saatte çıkış zili önce, öğrenci zili sonra ("sonuncu çalar" kuralında öğrenci zili kazanır).
            return list.Select((e, i) => new { e, i })
                       .OrderBy(x => x.e.Time)
                       .ThenBy(x => Rank(x.e.Type))
                       .ThenBy(x => x.i)
                       .Select(x => x.e).ToList();
        }

        static int Rank(BellType t) { return t == BellType.Cikis ? 0 : t == BellType.Ogrenci ? 1 : 2; }
    }
}
