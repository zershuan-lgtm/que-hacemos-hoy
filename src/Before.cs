using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace Enfoca
{
    /// Hasta la 3.6.1 la app se llamaba "¿Qué hacemos hoy?". Aqui esta todo lo que pasa al nombre nuevo lo que dejo esa version; fuera de este archivo ese nombre no aparece.
    static class Before
    {
        public const string Exe = "Que hacemos hoy.exe", Id = "QueHacemosHoy", Link = "Que hacemos hoy.lnk";
        public static string Data;      // --datos-antes: otra carpeta (pruebas)
        static string DataDir { get { return Data ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Id); } }
        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        /// La version anterior avisa que esta abierta con su propio nombre: hay que mirar los dos para no tocar los datos a la vez.
        public static Mutex[] Locks(bool own)
        {
            Func<string, string, Mutex> M = (n, d) => new Mutex(false, n + "-" + d.ToLowerInvariant().GetHashCode());
            return new[] { M(App.Name, Store.Dir), M(Id, own && Data == null ? Store.Dir : DataDir) };
        }
        public static bool Take(Mutex[] all, int ms)
        {
            for (int i = 0; i < all.Length; i++)
            {
                bool got; try { got = all[i].WaitOne(ms); } catch (AbandonedMutexException) { got = true; }
                if (!got) { Free(all.Take(i)); return false; }
            }
            return true;
        }
        public static void Free(System.Collections.Generic.IEnumerable<Mutex> all) { foreach (var m in all) m.ReleaseMutex(); }

        /// Con la app cerrada. Si no se puede mover, se usan donde estan y se prueba al abrir otra vez.
        public static void MoveData(bool own)
        {
            if (own && Data == null) return; var from = DataDir; var to = Store.Dir;
            if (!Directory.Exists(from) || File.Exists(Path.Combine(to, "datos.json"))) return;
            for (int i = 0; ; i++)
                try
                {
                    if (!Directory.Exists(to)) { Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.Move(from, to); return; }
                    // Ya habia una carpeta sin tareas: se juntan, y datos.json va al final para poder retomar si se corta.
                    foreach (var f in Directory.GetFileSystemEntries(from).OrderBy(x => Same(Path.GetFileName(x), "datos.json")))
                    {
                        var t = Path.Combine(to, Path.GetFileName(f)); if (File.Exists(t) || Directory.Exists(t)) t += ".anterior"; Directory.Move(f, t);
                    }
                    Directory.Delete(from); return;
                }
                catch (Exception x)
                {
                    if (File.Exists(Path.Combine(to, "datos.json"))) return;
                    if (i < 20 && x is IOException) { Thread.Sleep(100); continue; }
                    Store.Dir = from; App.Log(x); return;
                }
        }

        /// El inicio con Windows, con la eleccion del Administrador de tareas incluida.
        public static void MoveRun(string root, string path)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(root + @"\Run", true))
            {
                if (k == null || k.GetValue(Id) == null) return;
                k.SetValue(App.Name, "\"" + path + "\""); k.DeleteValue(Id, false);
            }
            using (var k = Registry.CurrentUser.OpenSubKey(root + @"\Explorer\StartupApproved\Run", true))
            {
                var v = k == null ? null : k.GetValue(Id); if (v == null) return;
                k.SetValue(App.Name, v, k.GetValueKind(Id)); k.DeleteValue(Id, false);
            }
        }

        /// Los anclados a la barra de tareas conservan su archivo: si no, Windows los suelta.
        public static void Relink(string dir, string from, string to, bool keep = false)
        {
            if (!Directory.Exists(dir)) return; dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (var f in Directory.GetFiles(dir, "*.lnk"))
            {
                dynamic l = sh.CreateShortcut(f); if (!Same((string)l.TargetPath, from)) continue;
                if (keep || !Same(Path.GetFileName(f), Link)) { l.TargetPath = to; l.WorkingDirectory = Path.GetDirectoryName(to); l.Save(); }
                else { App.Shortcut(Path.Combine(dir, App.Name + ".lnk"), to); File.Delete(f); }
            }
        }
    }
}
