# <img src="docs/icono.png" width="40" alt=""> Enfoca

App de escritorio para Windows 11: agenda, tareas del día, pomodoro, rachas y avisos. En español e inglés.

<p><img src="docs/hoy.png" width="260" alt="Panel de hoy en modo oscuro"> <img src="docs/clima.png" width="260" alt="Clima y qué ponerse"> <img src="docs/actividad.png" width="260" alt="Tiempo por programa y página"> <img src="docs/rachas.png" width="260" alt="Rachas en modo claro"></p>

- **Usarla:** descarga el exe desde Releases y ábrelo. En Ajustes, "Instalar" crea los accesos directos.
- **Actualizar:** Ajustes > Actualizaciones (desde la 2.1.0). También puedes abrir el exe nuevo con la app abierta. Tus datos se conservan.
- **Clima:** datos de [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0). Solo recibe el nombre de la ciudad que buscas y su ubicación aproximada.
- **Actividad:** viene apagada. Guarda nombres de programas y sitios con sus minutos, sin títulos ni direcciones completas, en `actividad.json`. No sale de tu PC.
- **Compilar:** `.\compilar.ps1` deja el programa en `dist\`; con `-Test` corre antes las pruebas. Hace falta Rust con la variante `x86_64-pc-windows-gnu` y MinGW (`windres` en el PATH).
- **Sonidos:** grabaciones con licencia CC0, con sus [créditos](sonidos/CREDITOS.md).
- **Tus datos:** `%APPDATA%\Enfoca\datos.json`. El enlace del calendario se guarda cifrado.

## Cómo trabajamos

1. Cada cambio va en su rama (`arreglo/...` o `nuevo/...`) y entra a `main` con un pull request. GitHub compila y corre las pruebas solo.
2. Lo que cambia se anota en `CHANGELOG.md`, bajo "Sin publicar".
3. Para publicar: sube el número en `Cargo.toml` y `Cargo.lock`, pasa las notas a una sección con ese número y crea la etiqueta:

```powershell
git tag v4.1.0
git push origin v4.1.0
```

GitHub arma el exe, lo prueba y lo publica en Releases.
