using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;

namespace QueHacemosHoy
{
    /// Sonidos grabados (ver src/sonidos/CREDITOS.md), embebidos en el exe. Si uno llega mientras suena otro, se mezclan.
    static class Sound
    {
        public static readonly string[] Tones = { "Kalimba", "Cajita de música", "Campanitas", "Tambor zen" };
        static readonly string[] Files = { "kalimba", "cajita", "glock", "tambor" };
        static readonly Dictionary<string, short[]> cache = new Dictionary<string, short[]>();
        static readonly Random rnd = new Random();
        static SoundPlayer player; static MemoryStream stream; static float[] now = new float[0]; static DateTime began; static string lastVoice = "";
        const int Rate = 44100;

        public static string Pick(string tone) { return Tones.Contains(tone) ? tone : Tones[0]; }   // tonos de la version anterior

        public static void Play(string what, string tone, int volume)
        {
            var name = what == "pop" ? "pop" : Files[Array.IndexOf(Tones, Pick(tone))] + "-" + what;
            Mix(Load(name), volume, what == "pop" ? .4 : .8);
        }
        public static string[] Voices(string kind) { return Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith(kind + "-")).OrderBy(n => n).ToArray(); }
        /// Miau, guau... sin repetir el mismo dos veces seguidas.
        public static void Voice(string kind, int volume)
        {
            var all = Voices(kind); if (all.Length == 0) return;
            var l = all.Where(n => n != lastVoice).ToArray(); if (l.Length == 0) l = all;
            lastVoice = l[rnd.Next(l.Length)]; Mix(Load(lastVoice.Replace(".wav", "")), volume, .8);
        }

        public static short[] Load(string name)
        {
            short[] d; if (cache.TryGetValue(name, out d)) return d;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".wav"))
            {
                if (s == null) return new short[0];
                var m = new MemoryStream(); s.CopyTo(m); var b = m.ToArray();
                d = new short[(b.Length - 44) / 2]; Buffer.BlockCopy(b, 44, d, 0, d.Length * 2);
            }
            return cache[name] = d;
        }

        static void Mix(short[] d, int volume, double k)
        {
            if (volume <= 0 || d.Length == 0) return;
            try
            {
                float gain = (float)(Math.Pow(volume / 100.0, 1.6) * k / 32768);
                int at = (int)Math.Min(int.MaxValue / 2, Math.Max(0, (DateTime.UtcNow - began).TotalSeconds * Rate)), rest = Math.Max(0, now.Length - at);
                var buf = new float[Math.Max(rest, d.Length)];
                for (int i = 0; i < rest; i++) buf[i] = now[at + i];
                for (int i = 0; i < d.Length; i++) buf[i] += d[i] * gain;
                var ms = new MemoryStream(); var b = new BinaryWriter(ms);
                Action<string> tag = s => b.Write(System.Text.Encoding.ASCII.GetBytes(s));
                tag("RIFF"); b.Write(36 + buf.Length * 2); tag("WAVEfmt "); b.Write(16); b.Write((short)1); b.Write((short)1);
                b.Write(Rate); b.Write(Rate * 2); b.Write((short)2); b.Write((short)16); tag("data"); b.Write(buf.Length * 2);
                foreach (var v in buf) b.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
                ms.Position = 0;
                if (player != null) { player.Stop(); player.Dispose(); stream.Dispose(); }
                now = buf; began = DateTime.UtcNow; stream = ms; player = new SoundPlayer(ms); player.Play();
            }
            catch (Exception) { /* sin dispositivo de audio: seguimos en silencio */ }
        }
    }
}
