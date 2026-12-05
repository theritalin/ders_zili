using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Serialization;

namespace OkulZili.Core
{
    public enum BellType { Ogrenci, Ogretmen, Cikis }

    public class BellEntry
    {
        [XmlIgnore]
        public TimeSpan Time { get; set; }

        /// <summary>XML için "HH:mm" metni.</summary>
        [XmlElement("Time")]
        public string TimeText
        {
            get { return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", (int)Time.TotalHours, Time.Minutes); }
            set
            {
                TimeSpan t;
                if (!TimeSpan.TryParseExact((value ?? "").Trim(), @"h\:mm", CultureInfo.InvariantCulture, out t))
                    throw new FormatException("Geçersiz saat: " + value);
                Time = t;
            }
        }

        public BellType Type { get; set; }
        public string Label { get; set; } = "";
        /// <summary>Boşsa türün varsayılan sesi kullanılır.</summary>
        public string SoundFile { get; set; } = "";
        public bool Enabled { get; set; } = true;

        public BellEntry() { }
        public BellEntry(TimeSpan time, BellType type, string label)
        {
            Time = time; Type = type; Label = label;
        }

        public BellEntry Clone()
        {
            return new BellEntry { Time = Time, Type = Type, Label = Label, SoundFile = SoundFile, Enabled = Enabled };
        }
    }

    public class DayProgram
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = "";
        public List<BellEntry> Entries { get; set; } = new List<BellEntry>();

        /// <summary>Saate göre kararlı sıralama: aynı saatteki girişlerin göreli sırası korunur.</summary>
        public void SortEntries()
        {
            Entries = Entries.Select((e, i) => new { e, i }).OrderBy(x => x.e.Time).ThenBy(x => x.i).Select(x => x.e).ToList();
        }

        public DayProgram Clone(string newName)
        {
            return new DayProgram { Id = Guid.NewGuid(), Name = newName, Entries = Entries.Select(e => e.Clone()).ToList() };
        }
    }

    public class BellConfig
    {
        public List<DayProgram> Programs { get; set; } = new List<DayProgram>();

        /// <summary>Pazartesi(0)..Pazar(6) için program kimliği; null = zil yok.</summary>
        [XmlIgnore]
        public Guid?[] DayAssignments { get; set; } = new Guid?[7];

        /// <summary>XML için: 7 eleman, boş metin = zil yok.</summary>
        [XmlArray("DayAssignments"), XmlArrayItem("Day")]
        public string[] DayAssignmentTexts
        {
            get { return DayAssignments.Select(g => g.HasValue ? g.Value.ToString() : "").ToArray(); }
            set
            {
                var r = new Guid?[7];
                if (value != null)
                    for (int i = 0; i < 7 && i < value.Length; i++)
                    {
                        Guid g;
                        if (Guid.TryParse(value[i], out g)) r[i] = g;
                    }
                DayAssignments = r;
            }
        }

        [XmlIgnore]
        public List<DateTime> Holidays { get; set; } = new List<DateTime>();

        [XmlArray("Holidays"), XmlArrayItem("Date")]
        public string[] HolidayTexts
        {
            get { return Holidays.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToArray(); }
            set
            {
                var l = new List<DateTime>();
                if (value != null)
                    foreach (var s in value)
                    {
                        DateTime d;
                        if (DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) l.Add(d.Date);
                    }
                Holidays = l;
            }
        }

        public string StudentSound { get; set; } = "";
        public string TeacherSound { get; set; } = "";
        public string ExitSound { get; set; } = "";
        public int Volume { get; set; } = 80;
        public int MaxPlaySeconds { get; set; } = 0;
        public bool Muted { get; set; }
        public bool StartWithWindows { get; set; } = true;
        public bool PreventSleep { get; set; } = true;
        /// <summary>Pencere tepsiye gizlenince verilen ilk bilgi balonu gösterildi mi?</summary>
        public bool TrayHintShown { get; set; }

        /// <summary>Pazartesi=0 ... Pazar=6.</summary>
        public static int DayIndex(DayOfWeek d) { return ((int)d + 6) % 7; }

        public Guid? GetAssignment(DayOfWeek d) { return DayAssignments[DayIndex(d)]; }
        public void SetAssignment(DayOfWeek d, Guid? id) { DayAssignments[DayIndex(d)] = id; }

        public DayProgram FindProgram(Guid? id)
        {
            return id.HasValue ? Programs.FirstOrDefault(p => p.Id == id.Value) : null;
        }

        /// <summary>Programı siler; ona atanmış günler "zil yok" olur.</summary>
        public void RemoveProgram(Guid id)
        {
            Programs.RemoveAll(p => p.Id == id);
            for (int i = 0; i < 7; i++)
                if (DayAssignments[i] == id) DayAssignments[i] = null;
        }

        public string SoundFor(BellEntry e)
        {
            if (!string.IsNullOrWhiteSpace(e.SoundFile)) return e.SoundFile;
            return DefaultSoundFor(e.Type);
        }

        public string DefaultSoundFor(BellType t)
        {
            switch (t)
            {
                case BellType.Ogrenci: return StudentSound;
                case BellType.Ogretmen: return TeacherSound;
                default: return ExitSound;
            }
        }

        /// <summary>İlk çalıştırma ayarı: Hafta İçi (Pzt-Cum) ve boş Hafta Sonu programı.</summary>
        public static BellConfig CreateDefault()
        {
            var cfg = new BellConfig();
            var weekday = new DayProgram { Name = "Hafta İçi" };
            weekday.Entries = ScheduleGenerator.Generate(new ScheduleOptions
            {
                FirstLessonStart = new TimeSpan(8, 30, 0),
                LessonMinutes = 40,
                BreakMinutes = 10,
                LessonCount = 10
            });
            var weekend = new DayProgram { Name = "Hafta Sonu" };
            cfg.Programs.Add(weekday);
            cfg.Programs.Add(weekend);
            for (int i = 0; i < 5; i++) cfg.DayAssignments[i] = weekday.Id;
            return cfg;
        }
    }
}
