//! Pedidos por HTTPS con lo que trae Windows.
use crate::wide;
use windows::core::*;
use windows::Win32::Networking::WinHttp::*;

#[derive(Debug, PartialEq, Clone, Copy)]
pub enum Fail { Offline, Code(u32), Cut, Big }

struct H(*mut core::ffi::c_void);
impl Drop for H { fn drop(&mut self) { if !self.0.is_null() { unsafe { let _ = WinHttpCloseHandle(self.0); } } } }

/// GET de una dirección https. Rechaza lo que pase de `max`.
pub fn get(url: &str, max: usize) -> std::result::Result<Vec<u8>, Fail> { get_with(url, max, &mut |_| ()) }
/// Avisa qué fracción va, si el otro lado dijo cuánto pesa.
pub fn get_with(url: &str, max: usize, part: &mut dyn FnMut(f64)) -> std::result::Result<Vec<u8>, Fail> {
    let some = |h: *mut core::ffi::c_void| if h.is_null() { Err(Fail::Offline) } else { Ok(H(h)) };
    let rest = url.strip_prefix("https://").ok_or(Fail::Offline)?;
    let (host, path) = rest.find(['/', '?']).map_or((rest, "/".to_string()), |i| (&rest[..i], if rest[i..].starts_with('?') { format!("/{}", &rest[i..]) } else { rest[i..].into() }));
    let (host, port) = host.split_once(':').map_or((host, 443), |(h, p)| (h, p.parse().unwrap_or(443)));
    let path = path.split('#').next().unwrap_or("/");
    unsafe {
        let s = some(WinHttpOpen(w!("Enfoca"), WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY, None, None, 0))?;
        let _ = WinHttpSetTimeouts(s.0, 10_000, 10_000, 15_000, 20_000);
        // Solo gzip: hay servidores (el del clima) cuyo "deflate" Windows no entiende.
        let _ = WinHttpSetOption(Some(s.0), WINHTTP_OPTION_DECOMPRESSION, Some(&WINHTTP_DECOMPRESSION_FLAG_GZIP.to_ne_bytes()));
        let c = some(WinHttpConnect(s.0, PCWSTR(wide(host).as_ptr()), port, 0))?;
        // Siempre cifrado, y Windows no sigue redirecciones que dejen de estarlo.
        let r = some(WinHttpOpenRequest(c.0, w!("GET"), PCWSTR(wide(path).as_ptr()), None, None, std::ptr::null(), WINHTTP_FLAG_SECURE | WINHTTP_FLAG_REFRESH))?;
        WinHttpSendRequest(r.0, None, None, 0, 0, 0).map_err(|_| Fail::Offline)?;
        WinHttpReceiveResponse(r.0, std::ptr::null_mut()).map_err(|_| Fail::Offline)?;
        let (mut code, mut n) = (0u32, 4u32);
        let _ = WinHttpQueryHeaders(r.0, WINHTTP_QUERY_STATUS_CODE | WINHTTP_QUERY_FLAG_NUMBER, None, Some(&mut code as *mut _ as _), &mut n, std::ptr::null_mut());
        if code != 200 { return Err(Fail::Code(code)); }
        let (mut total, mut n) = (0u32, 4u32);
        let _ = WinHttpQueryHeaders(r.0, WINHTTP_QUERY_CONTENT_LENGTH | WINHTTP_QUERY_FLAG_NUMBER, None, Some(&mut total as *mut _ as _), &mut n, std::ptr::null_mut());
        let (mut out, mut buf) = (Vec::new(), vec![0u8; 64 << 10]);
        loop {
            let mut n = 0;
            WinHttpReadData(r.0, buf.as_mut_ptr() as _, buf.len() as u32, &mut n).map_err(|_| Fail::Cut)?;
            if n == 0 { return Ok(out); }
            if out.len() + n as usize > max { return Err(Fail::Big); }
            out.extend(&buf[..n as usize]);
            if total > 0 { part(out.len() as f64 / total as f64); }
        }
    }
}
pub fn text(url: &str, max: usize) -> std::result::Result<String, Fail> { get(url, max).map(|d| String::from_utf8_lossy(&d).into_owned()) }
/// Para poner un texto en una dirección.
pub fn escape(s: &str) -> String { s.bytes().map(|b| if b.is_ascii_alphanumeric() || b"-_.~".contains(&b) { (b as char).to_string() } else { format!("%{b:02X}") }).collect() }
