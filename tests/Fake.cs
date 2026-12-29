using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
namespace QueHacemosHoy {
/// Clima y GitHub de mentira: las pruebas y las capturas no usan internet.
static class Fake {
    static string N(double d) { return d.ToString(System.Globalization.CultureInfo.InvariantCulture); }
    public static string Sky(DateTime now, int code, Func<int, double> feels, Func<int, double> rain, Func<int, int> codeAt = null, double uv = 0, double gust = 10) {
        var h = Enumerable.Range(0, 96).ToArray(); var z = now.Date; codeAt = codeAt ?? (i => code); Func<Func<int, string>, string> J = f => "[" + string.Join(",", h.Select(f)) + "]"; Func<int, bool> sun = i => i % 24 >= 7 && i % 24 < 19;
        Func<Func<int, string>, string> K = f => "[" + string.Join(",", Enumerable.Range(0, 4).Select(f)) + "]"; int n = now.Hour;
        return "{\"current\":{\"time\":\"" + now.ToString("yyyy-MM-ddTHH:mm") + "\",\"temperature_2m\":" + N(feels(n) + 1) + ",\"apparent_temperature\":" + N(feels(n)) + ",\"weather_code\":" + code + ",\"is_day\":" + (sun(n) ? 1 : 0) + ",\"wind_gusts_10m\":" + N(gust) + "},\"hourly\":{\"time\":" + J(i => "\"" + z.AddHours(i).ToString("yyyy-MM-ddTHH:mm") + "\"")
            + ",\"temperature_2m\":" + J(i => N(feels(i) + 1)) + ",\"apparent_temperature\":" + J(i => N(feels(i))) + ",\"precipitation_probability\":" + J(i => N(rain(i))) + ",\"weather_code\":" + J(i => "" + codeAt(i)) + ",\"uv_index\":" + J(i => sun(i) ? N(uv) : "null") + ",\"is_day\":" + J(i => sun(i) ? "1" : "0") + ",\"wind_gusts_10m\":" + J(i => N(gust))
            + "},\"daily\":{\"time\":" + K(i => "\"" + z.AddDays(i).ToString("yyyy-MM-dd") + "\"") + ",\"temperature_2m_min\":" + K(i => "" + (6 + i)) + ",\"temperature_2m_max\":" + K(i => "" + (15 + i)) + ",\"precipitation_probability_max\":" + K(i => "" + i * 30) + ",\"weather_code\":" + K(i => "" + new[] { 3, 61, 2, 0 }[i]) + "}}";
    }
    public static HttpListener Hub(int port, Func<string> json, Func<byte[]> exe) {
        var l = new HttpListener(); l.Prefixes.Add("http://127.0.0.1:" + port + "/"); l.Start();
        new Thread(() => { try { while (true) { var c = l.GetContext(); var j = json(); var b = c.Request.RawUrl.EndsWith("latest") ? Encoding.UTF8.GetBytes(j) : exe(); if (j == "") { c.Response.StatusCode = 404; b = new byte[0]; } c.Response.ContentLength64 = b.Length; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } } catch (HttpListenerException) { } catch (ObjectDisposedException) { } }) { IsBackground = true }.Start();
        return l;
    }
}}
