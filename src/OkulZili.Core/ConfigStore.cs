using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace OkulZili.Core
{
    public class ConfigStore
    {
        readonly string path;
        public string FilePath { get { return path; } }
        /// <summary>Yükleme sırasında bir sorun olduysa kullanıcıya gösterilecek açıklama.</summary>
        public string LoadWarning { get; private set; }
        /// <summary>Dosya yoktu, varsayılan oluşturuldu.</summary>
        public bool IsFirstRun { get; private set; }

        public ConfigStore(string path) { this.path = path; }

        static readonly XmlSerializer Serializer = new XmlSerializer(typeof(BellConfig));

        public BellConfig Load()
        {
            LoadWarning = null; IsFirstRun = false;
            if (!File.Exists(path))
            {
                IsFirstRun = true;
                return BellConfig.CreateDefault();
            }
            try
            {
                BellConfig cfg;
                using (var fs = File.OpenRead(path))
                    cfg = (BellConfig)Serializer.Deserialize(fs);
                if (cfg == null) throw new InvalidDataException("Boş ayar dosyası.");
                foreach (var p in cfg.Programs) p.SortEntries();
                return cfg;
            }
            catch (Exception ex)
            {
                string backup = path + ".bozuk-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string moved;
                try { File.Move(path, backup); moved = "Bozuk dosya şuraya yedeklendi: " + backup; }
                catch (Exception ex2) { moved = "Bozuk dosya yedeklenemedi (" + ex2.Message + ")."; }
                LoadWarning = "Ayar dosyası okunamadı (" + Describe(ex) + "). Varsayılan ayarlarla açıldı. " + moved;
                return BellConfig.CreateDefault();
            }
        }

        static string Describe(Exception ex)
        {
            return ex.InnerException != null ? ex.InnerException.Message : ex.Message;
        }

        /// <summary>Atomik kayıt: geçici dosyaya yaz, sonra asıl dosyanın yerine koy.</summary>
        public void Save(BellConfig cfg)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var xw = XmlWriter.Create(fs, new XmlWriterSettings { Indent = true }))
                Serializer.Serialize(xw, cfg);
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
    }
}
