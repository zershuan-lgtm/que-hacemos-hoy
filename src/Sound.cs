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
        public static readonly string[] Tones = { "Arpa", "Vibráfono", "Marimba", "Campanas de mano", "Kalimba" };
        static readonly string[] Files = { "arpa", "vibrafono", "marimba", "campanas", "kalimba" };
        static readonly Dictionary<string, string> Old = new Dictionary<string, string> { { "Cajita de música", "Arpa" }, { "Campanitas", "Campanas de mano" }, { "Tambor zen", "Marimba" } };   // tonos de versiones anteriores
        static readonly Random dice = new Random();
        static readonly Dictionary<string, short[]> cache = new Dictionary<string, short[]>();
        static SoundPlayer player; static MemoryStream stream; static float[] now = new float[0]; static DateTime began;
        const int Rate = 44100;

        public static string Pick(string tone) { string v; return Tones.Contains(tone) ? tone : tone != null && Old.TryGetValue(tone, out v) ? v : Tones[0]; }

        public static void Play(string what, string tone, int volume)
        {
            var name = what == "pop" ? "pop" : File_(tone) + "-" + what + (what == "listo" && dice.Next(2) == 1 ? "2" : "");       // dos versiones, para que no suene siempre igual
            Mix(Load(name), volume, what == "pop" ? .4 : .8);
        }
        public static string File_(string tone) { return Files[Array.IndexOf(Tones, Pick(tone))]; }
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
                int at = (int)Math.Min(int.MaxValue / 2, Math.Max(0, (DateTime.UtcNow - began).TotalSeconds * Rate) * 2), rest = Math.Max(0, now.Length - at);
                var buf = new float[Math.Max(rest, d.Length)];
                for (int i = 0; i < rest; i++) buf[i] = now[at + i];
                for (int i = 0; i < d.Length; i++) buf[i] += d[i] * gain;
                var ms = new MemoryStream(); var b = new BinaryWriter(ms);
                Action<string> tag = s => b.Write(System.Text.Encoding.ASCII.GetBytes(s));
                tag("RIFF"); b.Write(36 + buf.Length * 2); tag("WAVEfmt "); b.Write(16); b.Write((short)1); b.Write((short)2);
                b.Write(Rate); b.Write(Rate * 4); b.Write((short)4); b.Write((short)16); tag("data"); b.Write(buf.Length * 2);
                foreach (var v in buf) b.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
                ms.Position = 0;
                if (player != null) { player.Stop(); player.Dispose(); stream.Dispose(); }
                now = buf; began = DateTime.UtcNow; stream = ms; player = new SoundPlayer(ms); player.Play();
            }
            catch (Exception) { /* sin dispositivo de audio: seguimos en silencio */ }
        }
    }
}
