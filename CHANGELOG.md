# Cambios

Las versiones siguen [SemVer](https://semver.org/lang/es/): arreglos `2.0.x`, novedades `2.x.0`, cambios grandes `x.0.0`.

## [Sin publicar]

## [4.1.0] - 2027-01-02

### Cambiado
- Aspecto nuevo en todas las pantallas. Sigue el modo claro u oscuro y el color de énfasis de Windows, con fondo translúcido y esquinas redondeadas.
- El naranja del ícono marca el día y la hora actuales, y las distracciones.
- El tiempo que falta del foco se ve en un anillo, con una marca donde empieza el próximo evento.
- En la lista de tareas, los botones para empezar, dividir y borrar aparecen al pasar el cursor o con el teclado.
- El tamaño original del panel es un poco más grande. El tuyo no cambia.

### Quitado
- Los temas de colores, las letras y las formas a elección. Tus tareas y el resto de los ajustes se conservan.

## [4.0.0] - 2027-01-02

### Cambiado
- Enfoca está escrita de nuevo en Rust, con las mismas pantallas y funciones. El programa pesa 2,6 MB en lugar de 10,2 y usa mucha menos memoria.
- Tus datos siguen en el mismo archivo y la 3.7.0 también los puede abrir.
- Los sonidos están comprimidos.
- Las barras de volumen y transparencia usan los colores del tema.

### Falta
- Los lectores de pantalla todavía no leen esta versión. Si usas uno, quédate en la 3.7.0.

## [3.7.0] - 2027-01-01

### Cambiado
- La app ahora se llama Enfoca. Tus datos, tus ajustes, el inicio con Windows y los accesos directos pasan al nombre nuevo.
- Desde la 3.6.1 o anteriores, descarga `Enfoca.exe` y ábrelo con la app abierta: el botón de actualizar de esas versiones no reconoce el nombre nuevo del proyecto.
- Icono nuevo, también junto al reloj de Windows.

## [3.6.1] - 2026-12-31

### Corregido
- El recuadro de las pestañas y del resto de los botones ya no toca la letra ni queda cortado. Solo aparece al moverse con el teclado, no al hacer clic.
- Al editar una tarea se puede cambiar o quitar su hora.
- Una tarea con una hora que ya pasó avisa al día siguiente, no en el momento. "Plano 1:50" ya no se toma como hora.
- "5 min más" al terminar un foco vuelve a ofrecer el descanso y no suma otro pomodoro.
- Continuar automáticamente deja en foco la tarea que anuncia y se detiene tras dos horas sin uso de la PC.
- Las propuestas de tareas y de proyectos respetan el horario de "Tu día".
- "Todo hecho" ya no aparece si queda una rutina o el proyecto de hoy.
- Ver una sola tarea muestra las rutinas pendientes y permite cancelar un foco en pausa.
- Abrir un aviso ya no saca del modo compacto.
- El clima carga en el modo compacto aunque esté desactivado en Hoy.
- Volver a planear un proyecto en espera ya no borra el borrador que hubiera.
- Mientras un límite firme bloquea, no se puede apagar ni borrar el registro. El horario de trabajo no se puede mover si es lo que bloquea.
- Esc cierra primero el editor o el plan abierto y después vuelve al inicio.
- Un foco en pausa dice Continuar, no Empezar.

### Cambiado
- Desconectar un calendario, descartar un borrador y borrar una idea o un proyecto en espera piden un segundo clic.

## [3.6.0] - 2026-12-31

### Cambiado
- Diseño nuevo en todas las pantallas. El contenido va sobre una sola superficie, separado por espacio y líneas finas, en lugar de tarjetas.
- Solo el foco en marcha y los avisos de reunión y temporizador llevan relleno.
- Próximo evento muestra el día como una regla: cada raya es una hora y la aguja marca el momento actual.
- En Semana, el tramo grueso de la línea de cada día muestra cuánto está ocupado.
- La paleta Papel suma un naranja que solo marca el momento actual y la tarea en foco.
- El clima y la ropa se dibujan con una sola línea, en el color del texto.
- Los papelitos salen al marcar lo último que quedaba del día y al empezar o terminar un proyecto.
- Más contraste en los botones con las paletas claras.

## [3.5.0] - 2026-12-31

### Nuevo
- Sección Actividad: cuánto tiempo pasas en cada programa y página, por día y por semana. Viene apagada y todo queda en tu PC.
- Límites para programas y páginas: por día, durante el foco o en tu horario de trabajo. Tres maneras: solo avisa, pausa o firme.
- La pausa tapa la ventana sin cerrarla. Avisa 5 minutos y 1 minuto antes.
- Resumen al final del día y al empezar la semana.
- Actividad también puede estar en Hoy y en el modo compacto.
- Inglés. Se elige en Ajustes, Idioma. Quien ya usaba la app sigue en español; una instalación nueva sigue el idioma de Windows.

### Cambiado
- Textos reescritos en toda la app: más cortos, sin preguntas ni felicitaciones, y con un solo nombre para cada cosa.
- Los avisos dicen qué pasó y qué hace cada botón.
- Guardar ya no frena la app: se hace en segundo plano.
- La lista de tareas solo rehace los renglones que cambiaron.

### Arreglado
- El saludo decía que no había reuniones aunque no hubiera un calendario conectado.
- Textos cortados en Clima, en el reloj angosto y en los avisos con tres botones.

## [3.4.0] - 2026-12-30

### Nuevo
- El panel cambia de tamaño arrastrando cualquier borde. Ancho, pasa a dos columnas; bajo, se desliza entero. Semana, Rachas, Clima, Proyectos y Ajustes también se reparten en columnas.
- Escala de 60 a 180 %: Ctrl y la rueda del ratón, Ctrl con más, menos o cero, o desde Ajustes.
- Modo compacto con las partes que elijas y en tu orden: hora, clima, agenda, pomodoro o tareas. Tiene tamaño, escala y posición propios.

### Cambiado
- El panel ocupa menos: sin título y con tarjetas, botones y renglones más bajos.
- El aspecto de fábrica es Papel oscuro, letra Técnica y forma Recta.
- Animaciones más cortas y sin rebotes largos. Las tareas se deslizan a su nuevo lugar.
- Barras, flechas e interruptores se distinguen en todas las paletas.

## [3.3.0] - 2026-12-30

### Cambiado
- Sonidos nuevos: arpa, vibráfono, marimba, campanas de mano y kalimba. Son instrumentos reales grabados nota por nota, en estéreo y sin alterar el tono.
- El sonido de "listo" alterna dos versiones.
- El modo cristal llega a transparencia total. Los bordes se van con el resto.
- Sobre vidrio, la letra se aclara u oscurece según tu fondo de escritorio.
- El desenfoque de lo de atrás ahora es opcional y viene apagado.

## [3.2.0] - 2026-12-30

### Nuevo
- Sección Proyectos: eliges cuánto tiempo le das (tres semanas como máximo), lo divides en partes y te dice si entra antes de empezar.
- El avance se ve en dos barras, tiempo usado y trabajo hecho, con una frase que dice si llegas.
- Las ideas nuevas esperan en "Para la próxima versión". Para que una entre, otra parte tiene que salir.
- En los días que eliges, la parte que toca aparece en "Para hoy" y te la recuerda. Hay una revisión corta por semana y un aviso cuando hay que recortar.
- Al cerrar compara lo calculado con lo real. Con tres partes medidas, los próximos planes ya cuentan cuánto sueles tardar.

### Corregido
- Al pasar directo de una tarea a una rutina, los minutos de la tarea ya no se suman a la rutina.

## [3.1.0] - 2026-12-29

### Nuevo
- Anotar desde cualquier programa con Ctrl + Alt + Espacio. Se cambia o se apaga en Ajustes > Más opciones.
- Dividir una tarea en pasos chiquitos. Los avisos nombran el paso que toca.
- "Una sola cosa": esconde todo menos lo de ahora y su reloj.

### Cambiado
- El pomodoro ocupa un renglón cuando no está en marcha, así se ven más tareas.
- Ajustes muestra lo básico, y el resto está en "Más opciones".
- Los avisos pospuestos vuelven aunque cierres la app.

### Corregido
- Dos reuniones cercanas podían trabar los avisos. Ahora se muestra primero la próxima, y la que ya empezó cede el lugar.
- El aviso de una reunión actualiza cuánto falta y ofrece "Entrar" cuando corresponde.
- Si la PC estuvo suspendida, un pomodoro terminado hace rato ya no suena al volver ni cuenta para el día equivocado.
- Si el archivo de datos está ocupado, la app no abre con la lista vacía. Si está dañado, guarda una copia antes de empezar de nuevo.
- Si no se puede guardar, avisa y reintenta.
- Un evento mal escrito ya no deja afuera al resto del calendario.
- Editar una tarea ya no se interrumpe cuando llega un cambio.
- El panel vuelve a un lugar visible al cambiar de monitor o resolución.
- Las reuniones que se pisan ya no cuentan doble en la semana.
- Una descarga de actualización colgada se corta sola.

### Mejorado
- Los calendarios grandes se leen mucho más rápido.

## [3.0.0] - 2026-12-29

### Cambiado
- Los avisos salen en una tarjeta abajo a la derecha.
- Ícono nuevo.

### Quitado
- Las mascotas, sus voces, sus accesorios y sus ajustes.

## [2.1.0] - 2026-12-29

### Nuevo
- Botón para buscar e instalar actualizaciones, en Ajustes y en el menú de la bandeja.
- Reloj con cuánto queda de tu día.
- Clima de tu ciudad y qué abrigo llevar, con dibujos de cada prenda.
- Las partes del panel se apagan y se reordenan desde Ajustes.
- Control para cambiar el tamaño de la mascota.

### Arreglado
- La mascota quedaba hundida en el borde de la pantalla.

## [2.0.0] - 2026-12-29

### Nuevo
- Mascotas: gato gris, perrito, conejo y tortuga, además del ajolote.
- Sonidos y voces grabados, con licencia CC0.
- Rachas con escudos, puntos, niveles y accesorios.
- "Solo 5 minutos", "Elige por mí" y tareas con hora.
- Paletas, colores propios para claro y oscuro, letras y formas.
- Modo cristal cuando el cursor no está encima.
- Aviso para actualizar la copia instalada.

### Arreglado
- La casilla de las tareas no las marcaba.

## [1.0.0] - 2026-12-29

Primera versión: agenda de Google Calendar, tareas del día, pomodoro y mascota. Su código no quedó en este repositorio.
