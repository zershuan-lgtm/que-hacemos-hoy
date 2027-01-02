//! Sonidos grabados (ver sonidos/CREDITOS.md), dentro del programa. Si uno llega mientras suena otro, se mezclan.
use std::collections::HashMap;
use std::sync::mpsc::{channel, Sender};
use std::time::Instant;
use windows::core::*;
use windows::Win32::Media::Audio::*;
use windows::Win32::Media::MediaFoundation::*;
use windows::Win32::UI::Shell::SHCreateMemStream;

pub const TONES: [&str; 5] = ["Arpa", "Vibráfono", "Marimba", "Campanas de mano", "Kalimba"];
const RATE: u32 = 44100;
macro_rules! sounds { ($($n:literal)*) => { &[$(($n, include_bytes!(concat!("../sonidos/", $n, ".m4a")))),*] } }
const FILES: &[(&str, &[u8])] = sounds!("pop" "arpa-aviso" "arpa-alarma" "arpa-listo" "arpa-listo2" "vibrafono-aviso" "vibrafono-alarma" "vibrafono-listo" "vibrafono-listo2"
    "marimba-aviso" "marimba-alarma" "marimba-listo" "marimba-listo2" "campanas-aviso" "campanas-alarma" "campanas-listo" "campanas-listo2" "kalimba-aviso" "kalimba-alarma" "kalimba-listo" "kalimba-listo2");

/// El tono elegido, también con los nombres de versiones anteriores.
pub fn pick(tone: &str) -> usize { TONES.iter().position(|t| *t == tone).unwrap_or(match tone { "Campanitas" => 3, "Tambor zen" => 2, _ => 0 }) }

/// Decodifica y suena en su propio hilo: un clic no espera al audio.
#[derive(Default)]
pub struct Player { tx: Option<Sender<(String, f32)>> }
impl Player {
    pub fn play(&mut self, what: &str, tone: &str, volume: i32) {
        if volume <= 0 { return; }
        let file = ["arpa", "vibrafono", "marimba", "campanas", "kalimba"][pick(tone)];
        // Dos versiones, para que no suene siempre igual.
        let name = if what == "pop" { "pop".into() } else { format!("{file}-{what}{}", if what == "listo" && crate::dice(2) == 1 { "2" } else { "" }) };
        let gain = (volume as f32 / 100.0).powf(1.6) * if what == "pop" { 0.4 } else { 0.8 };
        let tx = self.tx.get_or_insert_with(|| { let (tx, rx) = channel(); std::thread::spawn(move || { let mut m = Mixer::default(); for (n, g) in rx { m.add(n, g); } }); tx });
        let _ = tx.send((name, gain));
    }
}
#[derive(Default)]
struct Mixer { known: HashMap<String, Vec<i16>>, now: Vec<f32>, began: Option<Instant>, wav: Vec<u8> }
impl Mixer {
    fn add(&mut self, name: String, gain: f32) {
        let d = self.known.entry(name.clone()).or_insert_with(|| FILES.iter().find(|f| f.0 == name).and_then(|f| decode(f.1).ok()).unwrap_or_default());
        if d.is_empty() { return; }
        let at = self.began.map_or(usize::MAX, |b| (b.elapsed().as_secs_f64() * RATE as f64) as usize * 2);
        let rest = self.now.get(at..).unwrap_or(&[]);
        let mut b = rest.to_vec();
        b.resize(b.len().max(d.len()), 0.0);
        for (x, v) in b.iter_mut().zip(d) { *x += *v as f32 / 32768.0 * gain; }
        let n = b.len() as u32 * 2;
        let mut w = Vec::with_capacity(44 + n as usize);
        w.extend(b"RIFF"); w.extend((36 + n).to_le_bytes()); w.extend(b"WAVEfmt "); w.extend(16u32.to_le_bytes()); w.extend([1, 0, 2, 0]);
        w.extend(RATE.to_le_bytes()); w.extend((RATE * 4).to_le_bytes()); w.extend([4, 0, 16, 0]); w.extend(b"data"); w.extend(n.to_le_bytes());
        for v in &b { w.extend(((v.clamp(-1.0, 1.0) * 32000.0) as i16).to_le_bytes()); }
        unsafe {
            let _ = PlaySoundW(None, None, SND_ASYNC); // suelta el anterior antes de cambiarlo
            self.wav = w;
            // Sin dispositivo de audio, en silencio.
            let _ = PlaySoundW(PCWSTR(self.wav.as_ptr() as _), None, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
        }
        self.now = b;
        self.began = Some(Instant::now());
    }
}
fn decode(d: &[u8]) -> Result<Vec<i16>> {
    unsafe {
        MFStartup(MF_VERSION, MFSTARTUP_LITE)?;
        let s = MFCreateMFByteStreamOnStream(&SHCreateMemStream(Some(d)).ok_or(Error::empty())?)?;
        s.cast::<IMFAttributes>()?.SetString(&MF_BYTESTREAM_CONTENT_TYPE, w!("audio/mp4"))?;
        let r = MFCreateSourceReaderFromByteStream(&s, None)?;
        let t = MFCreateMediaType()?;
        t.SetGUID(&MF_MT_MAJOR_TYPE, &MFMediaType_Audio)?;
        t.SetGUID(&MF_MT_SUBTYPE, &MFAudioFormat_PCM)?;
        for (k, v) in [(MF_MT_AUDIO_NUM_CHANNELS, 2), (MF_MT_AUDIO_SAMPLES_PER_SECOND, RATE), (MF_MT_AUDIO_BITS_PER_SAMPLE, 16)] { t.SetUINT32(&k, v)?; }
        let n = MF_SOURCE_READER_FIRST_AUDIO_STREAM.0 as u32;
        r.SetCurrentMediaType(n, None, &t)?;
        let mut out = vec![];
        loop {
            let (mut flags, mut sample) = (0, None);
            r.ReadSample(n, 0, None, Some(&mut flags), None, Some(&mut sample))?;
            if let Some(s) = sample {
                let b = s.ConvertToContiguousBuffer()?;
                let (mut p, mut len) = (std::ptr::null_mut(), 0);
                b.Lock(&mut p, None, Some(&mut len))?;
                out.extend(std::slice::from_raw_parts(p, len as usize).chunks_exact(2).map(|c| i16::from_le_bytes([c[0], c[1]])));
                b.Unlock()?;
            }
            if flags & MF_SOURCE_READERF_ENDOFSTREAM.0 as u32 != 0 { return Ok(out); }
        }
    }
}
#[cfg(test)]
mod tests {
    #[test]
    fn todos_suenan() { for f in super::FILES { let d = super::decode(f.1).unwrap(); assert!(d.len() > 4000 && d.iter().any(|v| v.abs() > 500), "{} {}", f.0, d.len()); } }
}
