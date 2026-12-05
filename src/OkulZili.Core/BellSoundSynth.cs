using System;
using System.IO;
using System.Text;

namespace OkulZili.Core
{
    /// <summary>Dış dosya olmadan üç zil sesini (16 bit PCM, mono, 44,1 kHz WAV) üretir.</summary>
    public static class BellSoundSynth
    {
        public const int SampleRate = 44100;
        const double Peak = 0.85;

        public static byte[] Create(BellType type)
        {
            switch (type)
            {
                case BellType.Ogrenci: return Student();
                case BellType.Ogretmen: return Teacher();
                default: return Exit();
            }
        }

        /// <summary>Klasik elektrikli zil: hızlı çekiç vuruşlu iki uzun çalış.</summary>
        public static byte[] Student()
        {
            double dur = 4.0;
            var b = new float[(int)(dur * SampleRate)];
            double[] freqs = { 1850, 2450, 3720, 5130 };
            double[] amps = { 1.0, 0.7, 0.45, 0.2 };
            double[][] rings = { new[] { 0.0, 1.6 }, new[] { 2.0, 3.6 } };
            for (int i = 0; i < b.Length; i++)
            {
                double t = (double)i / SampleRate;
                double gate = 0;
                foreach (var r in rings)
                {
                    if (t >= r[0] && t <= r[1])
                    {
                        double edge = Math.Min(Math.Min((t - r[0]) / 0.02, (r[1] - t) / 0.06), 1.0);
                        gate = Math.Max(gate, edge);
                    }
                }
                if (gate <= 0) continue;
                // 24 Hz çekiç vuruşu: her vuruşta hızlı sönen tını
                double ph = (t * 24.0) % 1.0;
                double hit = Math.Exp(-ph * 7.0) * 0.8 + 0.2;
                double s = 0;
                for (int k = 0; k < freqs.Length; k++) s += amps[k] * Math.Sin(2 * Math.PI * freqs[k] * t);
                b[i] = (float)(s * hit * gate);
            }
            return ToWav(b);
        }

        /// <summary>İki tonlu "ding-dong" gong.</summary>
        public static byte[] Teacher()
        {
            double dur = 3.0;
            var b = new float[(int)(dur * SampleRate)];
            AddBellNote(b, 659.25, 0.0, 1.0);   // ding (Mi)
            AddBellNote(b, 493.88, 1.1, 1.0);   // dong (Si, daha alçak)
            return ToWav(b);
        }

        static void AddBellNote(float[] buf, double f, double start, double gain)
        {
            double[] ratios = { 1.0, 2.0, 2.76, 4.07, 5.4 };
            double[] amps = { 1.0, 0.55, 0.3, 0.18, 0.1 };
            double[] decay = { 2.0, 2.6, 3.4, 4.6, 6.0 };
            int s0 = (int)(start * SampleRate);
            for (int i = s0; i < buf.Length; i++)
            {
                double t = (double)(i - s0) / SampleRate;
                double attack = Math.Min(t / 0.004, 1.0);
                double s = 0;
                for (int k = 0; k < ratios.Length; k++)
                    s += amps[k] * Math.Exp(-decay[k] * t) * Math.Sin(2 * Math.PI * f * ratios[k] * t);
                buf[i] += (float)(s * attack * gain);
            }
        }

        /// <summary>Kısa, neşeli bir melodi (Do majör) ve kapanış akoru.</summary>
        public static byte[] Exit()
        {
            double dur = 5.0;
            var b = new float[(int)(dur * SampleRate)];
            const double C5 = 523.25, E5 = 659.25, G5 = 783.99, C6 = 1046.5, A5 = 880.0, F5 = 698.46, D5 = 587.33;
            double[,] notes =
            {
                { C5, 0.00 }, { E5, 0.30 }, { G5, 0.60 }, { C6, 0.90 },
                { A5, 1.50 }, { F5, 1.80 }, { A5, 2.10 }, { G5, 2.40 },
                { E5, 3.00 }, { D5, 3.30 }, { E5, 3.60 }
            };
            for (int n = 0; n < notes.GetLength(0); n++) AddPluck(b, notes[n, 0], notes[n, 1], 0.9, 4.5);
            // Kapanış akoru
            double chord = 3.95;
            AddPluck(b, C5, chord, 0.8, 1.8);
            AddPluck(b, E5, chord, 0.7, 1.8);
            AddPluck(b, G5, chord, 0.7, 1.8);
            AddPluck(b, C6, chord, 0.6, 1.8);
            return ToWav(b);
        }

        static void AddPluck(float[] buf, double f, double start, double gain, double decay)
        {
            int s0 = (int)(start * SampleRate);
            for (int i = s0; i < buf.Length; i++)
            {
                double t = (double)(i - s0) / SampleRate;
                double env = Math.Min(t / 0.005, 1.0) * Math.Exp(-decay * t);
                if (t > 0.05 && env < 1e-4) break;
                double s = Math.Sin(2 * Math.PI * f * t) + 0.35 * Math.Sin(2 * Math.PI * f * 2 * t) * Math.Exp(-6 * t)
                           + 0.12 * Math.Sin(2 * Math.PI * f * 3 * t) * Math.Exp(-9 * t);
                buf[i] += (float)(s * env * gain * 0.5);
            }
        }

        /// <summary>Baş/son kısma, tepeyi 0,85'e normalleme ve WAV başlığı.</summary>
        static byte[] ToWav(float[] b)
        {
            int fadeIn = (int)(0.008 * SampleRate), fadeOut = (int)(0.12 * SampleRate);
            for (int i = 0; i < fadeIn && i < b.Length; i++) b[i] *= (float)i / fadeIn;
            for (int i = 0; i < fadeOut && i < b.Length; i++) b[b.Length - 1 - i] *= (float)i / fadeOut;
            double max = 0;
            foreach (var v in b) max = Math.Max(max, Math.Abs(v));
            double k = max > 0 ? Peak / max : 1;

            int dataLen = b.Length * 2;
            using (var ms = new MemoryStream(44 + dataLen))
            using (var w = new BinaryWriter(ms, Encoding.ASCII))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataLen);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);          // PCM
                w.Write((short)1);          // mono
                w.Write(SampleRate);
                w.Write(SampleRate * 2);    // bayt/sn
                w.Write((short)2);          // blok hizası
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(dataLen);
                foreach (var v in b) w.Write((short)Math.Round(v * k * 32767.0));
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
