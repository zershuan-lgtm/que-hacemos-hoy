using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QueHacemosHoy
{
    public class Release { public Version V; public string Notes = "", Url = "", Sha = ""; public string Name { get { return V.ToString(3); } } }

    /// Busca la ultima version publicada en GitHub, comprueba que llego entera y reemplaza el programa.
    static class Updater
    {
        public const string Repo = "zershuan-lgtm/que-hacemos-hoy";
        public static string Api = "https://api.github.com/repos/" + Repo + "/releases/latest", From = "https://github.com/" + Repo + "/releases/download/", From2 = "https://github.com/zershuan-lgtm/enfoca/releases/download/";      // por si el proyecto cambia de nombre
        public static Version Mine { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        /// null = ya tienes la ultima. Los errores salen con un mensaje para mostrar.
        public static async Task<Release> Check(Version mine)
        {
            Dictionary<string, object> o;
            try { o = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(await Net.Text(Api)); }
            catch (WebException x)
            {
                var r = x.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound) throw new InvalidOperationException(Lang.T("Todavía no hay versiones públicas para descargar.", "No public versions to download yet."));
                if (r != null && (int)r.StatusCode == 403) throw new InvalidOperationException(Lang.T("GitHub limitó las consultas por un rato. Prueba más tarde.", "GitHub is limiting requests for a while. Try again later."));
                throw new InvalidOperationException(Lang.T("Sin conexión con GitHub. Revisa tu internet y prueba de nuevo.", "Can't reach GitHub. Check your internet and try again."));
            }
            Version v; if (!Version.TryParse(((string)o["tag_name"]).TrimStart('v') + ".0", out v)) throw new InvalidOperationException(Lang.T("La versión publicada no se pudo leer.", "The published version couldn't be read."));
            if (v <= mine) return null;
            var a = ((object[])o["assets"]).Cast<Dictionary<string, object>>().FirstOrDefault(x => ((string)x["name"]).EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            object sha = null; if (a != null) a.TryGetValue("digest", out sha);
            var url = a == null ? "" : (string)a["browser_download_url"]; var s = sha as string ?? "";
            if (!(url.StartsWith(From, StringComparison.Ordinal) || url.StartsWith(From2, StringComparison.Ordinal)) || !s.StartsWith("sha256:")) throw new InvalidOperationException(Lang.T("La versión ", "Version ") + v.ToString(3) + Lang.T(" todavía no está lista para descargar.", " isn't ready to download yet."));
            return new Release { V = v, Notes = (o["body"] as string ?? "").Trim(), Url = url, Sha = s.Substring(7) };
        }

        public static async Task Install(Release r, string exe, Action<double> progress)
        {
            var tmp = exe + ".nuevo";
            try
            {
                try { await Net.Save(r.Url, tmp, progress); } catch (WebException) { throw new InvalidOperationException(Lang.T("Se cortó la descarga. Prueba de nuevo.", "The download was interrupted. Try again.")); }
                string got; using (var f = File.OpenRead(tmp)) using (var h = SHA256.Create()) got = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
                if (!string.Equals(got, r.Sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(Lang.T("La descarga no coincide con la versión publicada y no se instaló.", "The download doesn't match the published version and wasn't installed."));
                if (FileVersionInfo.GetVersionInfo(tmp).FileVersion != r.V.ToString()) throw new InvalidOperationException(Lang.T("El archivo descargado no es la versión ", "The downloaded file isn't version ") + r.Name + ".");
                // Windows deja renombrar un programa abierto; si algo falla, vuelve el que estaba.
                var old = exe + ".viejo"; File.Delete(old); File.Move(exe, old);
                try { File.Move(tmp, exe); } catch { File.Move(old, exe); throw; }
            }
            finally { try { File.Delete(tmp); } catch (IOException) { } }
        }
        public static void Clean(string exe) { try { File.Delete(exe + ".viejo"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
