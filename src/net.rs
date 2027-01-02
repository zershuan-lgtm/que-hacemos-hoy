//! Pedidos por HTTPS: la base baja, aquí se entiende la dirección.
use base::net::Ask;
pub use base::net::Fail;

/// GET de una dirección https. Rechaza lo que pase de `max`.
pub fn get(url: &str, max: usize) -> Result<Vec<u8>, Fail> { get_with(url, max, &mut |_| ()) }
/// Avisa qué fracción va, si el otro lado dijo cuánto pesa.
pub fn get_with(url: &str, max: usize, part: &mut dyn FnMut(f64)) -> Result<Vec<u8>, Fail> {
    let rest = url.strip_prefix("https://").ok_or(Fail::Offline)?;
    let (host, path) = rest.find(['/', '?']).map_or((rest, "/".to_string()), |i| (&rest[..i], if rest[i..].starts_with('?') { format!("/{}", &rest[i..]) } else { rest[i..].into() }));
    let (host, port) = host.split_once(':').map_or((host, 443), |(h, p)| (h, p.parse().unwrap_or(443)));
    let path = path.split('#').next().unwrap_or("/");
    let ask = Ask { agent: "Enfoca", host, port, path, gzip: true, fresh: true };
    base::net::get_with(&ask, max, &mut |n, total| { if total > 0 { part(n as f64 / total as f64); } true })
}
pub fn text(url: &str, max: usize) -> Result<String, Fail> { get(url, max).map(|d| String::from_utf8_lossy(&d).into_owned()) }
/// Para poner un texto en una dirección.
pub fn escape(s: &str) -> String { s.bytes().map(|b| if b.is_ascii_alphanumeric() || b"-_.~".contains(&b) { (b as char).to_string() } else { format!("%{b:02X}") }).collect() }
