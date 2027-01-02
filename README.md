# <img src="docs/icono.png" width="40" alt=""> Enfoca

App de escritorio para Windows 11: agenda, tareas del día, pomodoro, rachas y avisos. En español e inglés.

<p><img src="docs/hoy.png" width="260" alt="Panel de hoy en modo oscuro"> <img src="docs/clima.png" width="260" alt="Clima y qué ponerse"> <img src="docs/actividad.png" width="260" alt="Tiempo por programa y página"> <img src="docs/rachas.png" width="260" alt="Rachas en modo claro"></p>

- **Usarla:** descarga el exe desde Releases y ábrelo. En Ajustes, "Instalar en esta PC" crea los accesos directos.
- **Actualizar:** Ajustes > Actualizaciones (desde la 2.1.0). También puedes abrir el exe nuevo con la app andando. Tus datos se conservan.
- **Clima:** datos de [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0). Solo recibe el nombre de la ciudad que buscas y su ubicación aproximada.
- **Actividad:** viene apagada. Guarda nombres de programas y sitios con sus minutos, sin títulos ni direcciones completas, en `actividad.json`. No sale de tu PC.
- **Compilar:** `.\build.ps1` (no necesita instalar nada; `-Test` corre las pruebas, `-Shots carpeta` saca capturas).
- **Tus datos:** `%APPDATA%\Enfoca\datos.json`. El enlace del calendario se guarda cifrado.

| Archivo | Qué hace |
|---|---|
| `src/Brain.cs` | Pomodoro, recordatorios y cuánto insisten los avisos |
| `src/Ics.cs`, `src/Agenda.cs` | Lectura de Google Calendar |
| `src/Widget.cs`, `src/Ui.cs` | El panel, los colores y las animaciones |
| `src/Streaks.cs` | Rachas, niveles, apariencia y modo cristal |
| `src/Modules.cs` | Partes del panel, reloj, vista del clima y sección de actualizaciones |
| `src/Weather.cs`, `src/Art.cs` | Clima, consejo de abrigo y sus dibujos |
| `src/Before.cs` | Pasa a Enfoca lo que dejaron las versiones con el nombre anterior |
| `src/Updater.cs` | Busca, comprueba e instala versiones de GitHub |
| `src/Toast.cs` | La tarjeta de avisos |
| `src/Projects.cs`, `src/ProjectsUi.cs` | Proyectos con plazo fijo: reglas, avisos y pantallas |
| `src/Activity.cs`, `src/ActivityUi.cs` | Tiempo de uso, límites, resúmenes y su pantalla |
| `src/Watch.cs`, `src/Cover.cs` | Qué ventana está al frente y la pausa que la tapa |
| `src/Solo.cs` | Pasos de cada tarea y la vista de una sola tarea |
| `src/Quick.cs` | Atajo de teclado y ventana para agregar una tarea |
| `src/Lang.cs` | Idioma: cada texto lleva sus dos versiones juntas, `Lang.T("español", "inglés")` |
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
