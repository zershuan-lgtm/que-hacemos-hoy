//! Incrusta el ícono, la versión y el manifiesto con windres, que viene con MinGW.
use std::{env, process::Command};

fn main() {
    for f in ["enfoca.rc", "enfoca.ico", "enfoca.manifest"] { println!("cargo:rerun-if-changed={f}"); }
    let (obj, v) = (format!("{}/default-manifest.o", env::var("OUT_DIR").unwrap()), env::var("CARGO_PKG_VERSION").unwrap());
    let r = Command::new("windres").args(["enfoca.rc", "-O", "coff", "-o", &obj, "-D", &format!("NUMEROS={},0", v.replace('.', ",")), "-D", &format!("VERSION=\\\"{v}.0\\\"")]).status();
    assert!(r.is_ok_and(|s| s.success()), "windres falló: ¿está MinGW en el PATH?");
    // GCC agrega siempre su propio default-manifest.o: con -B encuentra antes este, que ya trae todo.
    println!("cargo:rustc-link-arg=-B{}/", env::var("OUT_DIR").unwrap());
}
