# Rifapru 1.3.0 para Windows

Para instalar o actualizar en otro PC, comparte solo **Instalador\Rifapru-Setup-1.3.0-x64.exe**. Cierra Rifapru y ejecuta el instalador en la misma cuenta de Windows. Se conserva la carpeta seleccionada y el ajuste del fondo. Requiere Windows 10 versión 2004 o posterior o Windows 11 de 64 bits con .NET Framework 4.8.

Para usar la copia del proyecto, abre **Rifapru.exe** con doble clic. Conserva **Rifapru.exe.config** y la carpeta **motor** junto al programa. Puedes crear un acceso directo al ejecutable.

1. Copia el enlace de un video que tengas permiso para descargar.
2. Pulsa **Pegar** y después **Analizar**. También puedes pegar con Ctrl + V y pulsar Intro.
3. Elige **Video** o **Audio**. Revisa la calidad, el formato y las opciones de la vista previa.
4. Escoge los archivos adicionales que quieras guardar y confirma con el botón de descarga.
5. Pulsa **Abrir carpeta** para encontrar el resultado. La ubicación inicial es **Videos\Rifapru** dentro de tu perfil de Windows. Si ya habías elegido otra carpeta, se conserva esa selección. **Cambiar** permite elegir otra carpeta y recuerda la selección en el equipo.

## Audio y preferencias

**Original** extrae la pista sin volver a comprimir. Por ejemplo, el audio Opus de WebM se guarda en un archivo .opus y el audio AAC se guarda como .m4a. En **Audio de origen** puedes elegir una pista específica si la fuente ofrece varias. La opción máxima depende de las pistas disponibles. DRC identifica las versiones de rango dinámico comprimido.

Para convertir, selecciona **MP3**, **M4A (MP4)** u **Opus**. Un bitrate superior no recupera calidad perdida. Automático evita convertir pistas compatibles cuando es posible y, si hay que convertir, usa 192 kb/s para AAC o MP3 y 160 kb/s para Opus. Título y artista se escriben según la información publicada. La carátula se obtiene de la miniatura disponible.

**Preferencias** guarda los ajustes para enlaces nuevos. Cambiar una opción de la vista previa actual solo afecta a esa descarga.

## Listas, idiomas y recortes

- Usa una lista pública de YouTube con el parámetro list. En **Pistas** puedes seleccionar todas o elegir algunas. **Como álbum** activa audio, etiquetas y carátula, crea una carpeta con el nombre de la lista y conserva el número de pista original. La aplicación procesa una pista por vez. Si cancelas, las completadas se conservan.
- En una lista se eligen límites comunes de calidad y los subtítulos se comprueban para cada elemento. En enlaces individuales puedes seleccionar pistas manuales o automáticas por idioma. Para obtener solo un video de una lista, pega su enlace individual sin el parámetro list.
- **Subtítulos** ofrece SRT o VTT separados y la posibilidad de incrustarlos en video MP4 o MKV. Al elegir audio con la preferencia de incrustar se usa SRT aparte.
- **Recortar** acepta MM:SS o HH:MM:SS en enlaces individuales. FFmpeg procesa localmente el archivo completo y ajusta los subtítulos al fragmento. Reserva espacio temporal suficiente. El video se recodifica para recortar y, en audio original, los límites se ajustan a paquetes de audio.

## Ventana y fondo interactivo

- Maximiza la ventana con el botón de Windows para conservar la barra de tareas. El diseño se adapta al espacio disponible y apila los paneles en ventanas estrechas.
- Para ocupar el monitor entero, pulsa **F11** o el icono de las cuatro esquinas. **Esc** o **F11** recuperan la ventana anterior.
- El botón de destellos activa o desactiva el brillo que sigue al puntero y el movimiento suave del paisaje. La aplicación recuerda esta preferencia en el equipo.
- El botón **×** del campo borra el enlace y permite empezar una nueva descarga.

## Qué se guarda

- **Automático** conserva los códecs de origen y deja que el motor elija el contenedor. Puede combinar pistas de audio y video. **MP4** y **MKV** solicitan un cambio de contenedor sin volver a comprimir. Si el formato no admite las pistas de origen, prueba la opción automática.
- **Calidad** muestra las dimensiones que comunica el sitio. Un video vertical de 1080 × 1920 aparece como 1080p. El programa no amplía la resolución. La calidad más alta puede necesitar un reproductor compatible con los códecs de origen.
- **Datos JSON** crea un archivo JSON aparte. Según la fuente, incluye título, fecha, autor, descripción, duración, etiquetas, contadores públicos, datos técnicos y origen. El enlace omite los parámetros de consulta por privacidad, salvo el identificador del video de YouTube. Los datos pueden incluir información personal del autor. Revísalos antes de compartir el archivo.
- **Miniatura** guarda una imagen aparte si está disponible. Algunas páginas no ofrecen estos archivos.
- Los archivos de una descarga comparten un identificador corto para distinguir descargas repetidas. Si cancelas, pueden quedar archivos parciales.

## Cuando X u otro sitio pide sesión o tiene restricción de edad

Pega el enlace de la publicación original y pulsa **Analizar**. En X, si falla la consulta normal, Rifapru prueba automáticamente las fuentes públicas alternativas (VxTwitter y FxTwitter) y reutiliza tu sesión guardada si ya iniciaste sesión antes. En otros sitios, si detecta un bloqueo HTTP 403/bot, reintenta automáticamente con compatibilidad de navegador.

Si el video exige sesión o tiene restricción de edad, aparecerá **Abrir en X** o **Iniciar sesión en el sitio**:

1. Pulsa el botón. Se abre una ventana independiente (puedes minimizar o cerrar sin congelar Rifapru) con Microsoft Edge WebView2 usando un perfil persistente exclusivo de Rifapru.
2. Inicia sesión en la página si te lo pide. Tu sesión quedará guardada para futuras descargas. Usa **Cerrar sesión** cuando quieras borrarla.
3. Pulsa **Usar este video** (en X) o **Usar sesión y analizar** (en otros sitios). Rifapru exporta las cookies de forma automática al motor `yt-dlp`, cierra el visor limpiamente y analiza el enlace de nuevo (en X también guarda la dirección MP4 directa como respaldo).

En **Preferencias → Sesión / cookies** también puedes elegir usar las cookies de Firefox, Microsoft Edge, Google Chrome, Brave, un archivo `cookies.txt` o desactivar cookies. Para mayor velocidad, Rifapru prioriza descargas HTTP MP4 directas cuando coinciden con la resolución elegida, descarga fragmentos en paralelo (`-N 8`) y mantiene caché local de `yt-dlp`.

## Alcance y mantenimiento

Usa enlaces HTTP o HTTPS de confianza. Además de medios individuales se admiten listas de YouTube. No importa contraseñas ni sesiones del navegador. No está diseñado para directos, contenido privado ni material protegido por DRM. La disponibilidad, el acceso por región y las calidades dependen del sitio. Consulta [sitios compatibles con yt-dlp](https://github.com/yt-dlp/yt-dlp/blob/master/supportedsites.md).

Si un sitio cambia, cierra la aplicación y ejecuta en PowerShell desde esta carpeta la orden `.\motor\yt-dlp.exe --ignore-config -U` para comprobar si hay una actualización oficial. El programa usa [yt-dlp](https://github.com/yt-dlp/yt-dlp), [FFmpeg y FFprobe](https://ffmpeg.org/) y, [Node.js](https://nodejs.org/) para el análisis de YouTube. El instalador incluye Node.js. La copia del proyecto también busca Node.js en la ruta estándar. No se necesita instalar Python.

## Código y pruebas

La interfaz usa C# y WPF en Windows de 64 bits. Para recompilar, cierra la aplicación y ejecuta `.\src\compilar.ps1` desde PowerShell en esta carpeta. El script `.\pruebas\probar.ps1` genera dos resoluciones de un patrón sintético con pista de audio silenciosa, sirve los archivos solo en la interfaz local y verifica los videos descargados con FFprobe.
