# Compila Enfoca y deja el resultado en dist\. Con -Test, antes corre las pruebas.
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:USERPROFILE\.winlibs\mingw64\bin;$env:PATH"
# Ruta corta: el enlazador falla si la carpeta del proyecto es muy profunda
$env:CARGO_TARGET_DIR = "$env:TEMP\enfoca-target"
# Sin esto el .exe lleva adentro rutas con el nombre de usuario
$env:CARGO_ENCODED_RUSTFLAGS = "--remap-path-prefix=$env:USERPROFILE=~$([char]0x1f)--remap-path-prefix=$PSScriptRoot=."
Set-Location $PSScriptRoot
if ($Test) { cargo test --locked; if ($LASTEXITCODE) { exit $LASTEXITCODE } }
cargo build --release --locked
if ($LASTEXITCODE) { exit $LASTEXITCODE }
New-Item -ItemType Directory -Force dist | Out-Null
Copy-Item "$env:CARGO_TARGET_DIR\release\enfoca.exe" dist\Enfoca.exe -Force
