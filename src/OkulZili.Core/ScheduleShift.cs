using System;
using System.Collections.Generic;
using System.Linq;

namespace OkulZili.Core
{
    /// <summary>Bir zilin saati değişince sonraki zilleri kaydırma (ör. teneffüsü uzatmak için).</summary>
    public static class ScheduleShift
    {
        static readonly TimeSpan Last = new TimeSpan(23, 59, 0);

        static IEnumerable<BellEntry> Affected(IEnumerable<BellEntry> entries, BellEntry edited, TimeSpan oldTime)
        {
            return entries.Where(x => !ReferenceEquals(x, edited) && x.Time > oldTime);
        }

        /// <summary>Düzenlenen zil hariç, eski saatten kesin sonra olan (etkin/etkisiz) zil sayısı.</summary>
        public static int CountAfter(IEnumerable<BellEntry> entries, BellEntry edited, TimeSpan oldTime)
        {
            return Affected(entries, edited, oldTime).Count();
        }

        /// <summary>
        /// Eski saatten kesin sonra olan ziller delta kadar kaydırılır. Biri 00:00-23:59 dışına düşecekse
        /// hiçbiri değişmez ve -1 döner. Aksi halde kaydırılan zil sayısı döner.
        /// </summary>
        public static int ShiftLater(IList<BellEntry> entries, BellEntry edited, TimeSpan oldTime, TimeSpan delta)
        {
            var list = Affected(entries, edited, oldTime).ToList();
            foreach (var x in list)
            {
                var t = x.Time + delta;
                if (t < TimeSpan.Zero || t > Last) return -1;
            }
            foreach (var x in list) x.Time += delta;
            return list.Count;
        }
    }
}
