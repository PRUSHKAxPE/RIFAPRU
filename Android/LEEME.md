# Rifapru 1.3 para Android

Abre **APK/Rifapru-1.3.0.apk** en un teléfono Android 10 o posterior. Si ya tienes una versión anterior (1.0.0–1.2.0) firmada desde este proyecto, elige **Actualizar**. En una instalación nueva, pulsa **Instalar**. Si Android pide autorización para abrir instaladores desde Archivos, revisa el origen del APK y retira el permiso al terminar. Las arquitecturas incluidas son arm64-v8a, armeabi-v7a y x86_64.

## Tu primera descarga

1. Pega una URL o comparte el enlace con Rifapru. Al pulsar **Analizar enlace** solo se consultan los datos y la vista previa. La primera consulta también prepara el motor en el teléfono.
2. Elige **Video** para guardar un video completo con sonido cuando exista o **Audio** para extraer la pista de audio. Revisa los ajustes y confirma con el botón de descarga al final de la vista.
3. Elige la carpeta con **Cambiar**. La ubicación inicial es **Descargas/Rifapru**. El permiso de notificaciones permite seguir y cancelar la descarga en segundo plano.

## Calidad y formatos

- **Original** conserva los datos de audio sin volver a codificarlos. Rifapru puede cambiar el contenedor para guardar solo la pista. Por ejemplo, Opus de WebM se guarda en .opus y AAC en .m4a. La máxima disponible depende de lo que ofrezca el sitio.
- **Audio de origen** permite seleccionar una pista concreta entre las que tengan audio independiente. Si la fuente combina audio y video, Rifapru extrae el sonido del archivo combinado.
- **MP3, M4A (audio MP4) y Opus** permiten elegir el bitrate de salida. En automático se aprovecha la pista compatible si es posible. Si hace falta convertir se usan 192 kb/s para MP3 o AAC y 160 kb/s para Opus. Una cifra mayor no restaura información ausente en el original.
- **Video** permite elegir resolución y contenedor automático, MP4 o MKV. Las conversiones de contenedor requieren códecs compatibles.
- **Extras** permite guardar la miniatura y datos JSON por separado. La carátula incrustada en audio utiliza la miniatura de cada pista cuando está disponible.
- **Preferencias** guarda valores para siguientes enlaces. Para configurar cada tipo de medio, selecciona su pestaña y vuelve a dejar marcada la que prefieras antes de guardar. Los cambios de la vista previa se aplican solo al enlace actual.

## Listas de YouTube

Usa una URL con el parámetro `list`. Para descargar únicamente un video que forma parte de una lista, comparte el enlace individual sin ese parámetro. Toca **Pistas** para marcar todas o parte. **Guardar como álbum** cambia a audio, crea una subcarpeta con el título de la lista y etiqueta con título, artista cuando esté disponible, álbum y posición original. Se puede desactivar la carátula.

Para evitar una consulta por cada pista al abrir una lista, Rifapru muestra los títulos disponibles y usa criterios de calidad e idioma comunes. Los formatos concretos y los subtítulos se resuelven por elemento. Las pistas se procesan en orden. Una cancelación conserva las ya guardadas.

## Subtítulos y cortes

- Elige subtítulos manuales o automáticos disponibles por idioma. Para listas y preferencias, elige idiomas y se buscará primero la versión manual. Puedes guardar SRT o VTT por separado o incrustarlos en video. Si se utiliza audio y la preferencia era incrustar, se guarda SRT.
- En un enlace individual, pulsa **Recortar**, indica inicio y fin en MM:SS o HH:MM:SS y pulsa **Aplicar**. Para quitarlo utiliza **Quitar**. FFmpeg recorta en el teléfono después de descargar la fuente. Reserva espacio y datos para el original y el resultado. El video se recodifica para cortes precisos. En audio original se conservan los paquetes y los límites pueden variar ligeramente.
- Los controles de destellos y pantalla completa siguen disponibles. Si X no devuelve un video público, Rifapru prueba automáticamente las fuentes públicas alternativas **VxTwitter** y **FxTwitter** (incluyendo enlaces `fxtwitter.com`, `vxtwitter.com`, `fixupx.com`, `fixvx.com` y `twittpr.com`).
- Si X u otro sitio pide iniciar sesión o tiene restricción de edad (+18), pulsa **Abrir en X** o **Iniciar sesión en el sitio**. El visor integrado conserva tu sesión en Rifapru para futuras descargas y exporta las cookies en formato Netscape al motor `yt-dlp`. Pulsa **Salir** dentro del visor cuando quieras cerrar la sesión.
- Para mayor velocidad, Rifapru prioriza descargas HTTP MP4 directas cuando coinciden con la resolución elegida, descarga fragmentos en paralelo (`-N 8`) y mantiene caché local. No se admiten directos ni contenidos con DRM.

## Compilar

Ejecuta `.\compilar.ps1` desde esta carpeta en PowerShell 7 con JDK de Android Studio, Android SDK 36 y build-tools 36.0.0. Los componentes de terceros se comprueban por SHA-256. Consulta LICENCIAS.txt. La clave y contraseña protegida por Windows se conservan en `%USERPROFILE%\.android\rifapru`. Mantenlas privadas y conserva una copia segura para actualizaciones. La protección DPAPI está asociada al usuario y al equipo.

El módulo `src/media.py` se empaqueta en los assets y se ejecuta con el Python integrado. Para probar su procesamiento en Windows tras compilar, ejecuta `python -B probar_media.py`. Usa el yt-dlp de la caché de compilación y FFmpeg de la carpeta motor, con imágenes y silencio sintéticos en una carpeta temporal.
