# ¿Qué hacemos hoy?

App de escritorio para Windows 11: agenda, tareas del día, pomodoro, rachas y una mascota (gato, perrito, conejo, tortuga o ajolote) que te avisa.

<p><img src="docs/hoy.png" width="260" alt="Panel de hoy en modo oscuro"> <img src="docs/rachas.png" width="260" alt="Rachas en modo claro"></p>
<p><img src="docs/mascotas.png" width="526" alt="Mascotas"></p>

- **Usarla:** descarga el exe desde Releases y ábrelo. En Ajustes, "Instalar en esta PC" crea los accesos directos.
- **Actualizar:** abre el exe nuevo con la app andando y ofrece reemplazarla; tus datos se conservan.
- **Compilar:** `.\build.ps1` (no necesita instalar nada; `-Test` corre las pruebas, `-Shots carpeta` saca capturas).
- **Tus datos:** `%APPDATA%\QueHacemosHoy\datos.json`. El enlace del calendario se guarda cifrado.

| Archivo | Qué hace |
|---|---|
| `src/Brain.cs` | Pomodoro, recordatorios y cuánto insiste la mascota |
| `src/Ics.cs`, `src/Agenda.cs` | Lectura de Google Calendar |
| `src/Widget.cs`, `src/Ui.cs` | El panel, los colores y las animaciones |
| `src/Streaks.cs` | Rachas, niveles, apariencia y modo cristal |
| `src/Pet.cs`, `src/Critter.cs` | Movimiento y dibujo de la mascota |
| `src/Sound.cs`, `src/sonidos/` | Sonidos grabados y sus créditos (CC0) |

## Cómo trabajamos

1. Cada cambio va en su rama (`arreglo/...` o `nuevo/...`) y entra a `main` con un pull request. GitHub compila y corre las pruebas solo.
2. Lo que cambia se anota en `CHANGELOG.md`, bajo "Sin publicar".
3. Para publicar: sube el número en `AssemblyVersion` (`src/Program.cs`), pasa las notas a una sección con ese número y crea la etiqueta:

```powershell
git tag v2.1.0
git push origin v2.1.0
```

GitHub arma el exe, lo prueba y lo publica en Releases.
