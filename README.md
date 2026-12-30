<div align="center">

<img src="src/Rifapru.png" alt="Rifapru" width="128" />

# Rifapru

**Descargador rápido de video y audio para Windows y Android**

Descarga videos, música, listas completas de YouTube y contenido de X/Twitter (incluidos videos con restricción de edad mediante sesión integrada) con una interfaz limpia y sin anuncios.

![Versión](https://img.shields.io/badge/versi%C3%B3n-1.2.0-8A74F9?style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![Android](https://img.shields.io/badge/Android-10%2B-3DDC84?style=for-the-badge&logo=android&logoColor=white)

<br />

[![Descargar para Windows](https://img.shields.io/badge/Descargar%20para%20Windows-(.exe)-6C5CE7?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/PRUSHKAxPE/rifapru/releases/latest/download/Rifapru-Setup-1.2.0-x64.exe)
&nbsp;&nbsp;
[![Descargar para Android](https://img.shields.io/badge/Descargar%20para%20Android-(.apk)-26A65B?style=for-the-badge&logo=android&logoColor=white)](https://github.com/PRUSHKAxPE/rifapru/releases/latest/download/Rifapru-1.2.0.apk)

<sub>[Ver todos los lanzamientos (Releases)](https://github.com/PRUSHKAxPE/rifapru/releases/latest)</sub>

</div>

---

## Capturas de pantalla

<div align="center">

### Windows
<img src="pruebas/interfaz.png" alt="Interfaz principal de Rifapru en Windows" width="49%" />
<img src="pruebas/audio.png" alt="Modo audio de Rifapru en Windows" width="49%" />

<br /><br />

### Android
<img src="Android/Rifapru-Android.png" alt="Rifapru en Android" width="280" />

</div>

---

## Características principales

- **Descargas rápidas:** prioriza archivos MP4 HTTP directos cuando coinciden con la resolución elegida, usa descarga paralela de fragmentos (`-N 8`) y caché local persistente.
- **X/Twitter y sitios compatibles:** soporta `x.com`, `twitter.com`, `fxtwitter.com`, `vxtwitter.com`, `fixupx.com`, `fixvx.com` y `twittpr.com`, con respaldo automático mediante las APIs públicas de VxTwitter y FxTwitter.
- **Videos con restricción de edad (+18) o sesión:** visor integrado persistente que guarda tu sesión y exporta cookies automáticamente para `yt-dlp`, con botón para cerrar sesión cuando quieras. En Windows también puedes elegir Firefox, Edge, Chrome, Brave o un archivo `cookies.txt` desde **Preferencias**.
- **Video y audio flexibles:**
  - Video en calidad original (**Automático**, **MP4** o **MKV**).
  - Audio **Original** sin recodificar (`.opus`, `.m4a`, etc.) o conversión a **MP3**, **M4A** u **Opus** con bitrate configurable, etiquetas y carátula.
- **Listas de YouTube como álbum:** selecciona pistas, numéralas automáticamente y guárdalas en una carpeta con título, artista y carátula.
- **Subtítulos y recorte:** descarga subtítulos manuales o automáticos (SRT/VTT separados o incrustados) y recorta fragmentos `MM:SS` / `HH:MM:SS` localmente con FFmpeg.
- **Preferencias personalizables:** incluye la versión visible de la app y botones **Desmarcar todo / Marcar todo** para elegir exactamente qué casillas se marcan al abrir Rifapru.
- **Fondo interactivo y pantalla completa:** activa o desactiva los efectos visuales y usa `F11` en Windows.

---

## Instalación

### Windows (10 versión 2004+ / 11 de 64 bits)
1. Pulsa **[Descargar para Windows (.exe)](https://github.com/PRUSHKAxPE/rifapru/releases/latest/download/Rifapru-Setup-1.2.0-x64.exe)**.
2. Ejecuta `Rifapru-Setup-1.2.0-x64.exe`.
   - *Nota:* como el instalador no tiene firma digital comercial, Windows SmartScreen puede mostrar **«Windows protegió su PC»**. Pulsa **Más información → Ejecutar de todas formas**.
3. En el asistente puedes dejar marcada la casilla **«Crear un acceso directo en el escritorio»**.

### Android (10 o posterior)
1. Pulsa **[Descargar para Android (.apk)](https://github.com/PRUSHKAxPE/rifapru/releases/latest/download/Rifapru-1.2.0.apk)** desde tu teléfono.
2. Abre el archivo descargado y concede permiso temporal para instalar apps desde tu navegador o gestor de archivos.
3. Si ya tenías una versión anterior de Rifapru, elige **Actualizar**. Incluye arquitecturas `arm64-v8a`, `armeabi-v7a` y `x86_64`.

---

## Verificación de archivos (SHA-256)

| Archivo | Tamaño | SHA-256 |
| --- | --- | --- |
| `Rifapru-Setup-1.2.0-x64.exe` | 421.49 MB | `73C73CF1E7E14FFB36EF7D424AF03EA47650DE25B4955414AE0C93077481BBF5` |
| `Rifapru-1.2.0.apk` | 144.67 MB | `EF9FF4A848E10232987245F4C97C6A641A5E0BC571CC2BB3489FB844504240D2` |

Puedes comprobar la suma en Windows PowerShell con:
```powershell
Get-FileHash .\Rifapru-Setup-1.2.0-x64.exe
```

---

## Uso rápido

1. Copia el enlace de un video, audio o lista que tengas permiso para descargar.
2. Pégalo en Rifapru y pulsa **Analizar**.
3. Elige **Video** o **Audio**, ajusta calidad, formato, subtítulos o recorte si lo necesitas y pulsa **Descargar**.
4. Si el sitio pide sesión o tiene restricción de edad, pulsa **Abrir en X** / **Iniciar sesión en el sitio** para iniciar sesión una sola vez en el visor integrado.

---

<details>
<summary><strong>Para desarrolladores: compilar desde el código fuente</strong></summary>

### Windows
- Requiere Windows 10/11 x64 con .NET Framework 4.8 y los binarios en `motor\` (`yt-dlp.exe`, `ffmpeg.exe`, `ffprobe.exe` y DLLs de WebView2).
- Ejecuta en PowerShell desde la raíz del proyecto:
  ```powershell
  .\src\compilar.ps1
  ```
- Para generar el instalador con Inno Setup, consulta [src/instalador/LEEME.md](src/instalador/LEEME.md).

### Android
- Requiere JDK de Android Studio (Java 17), Android SDK 36 y build-tools `36.0.0`.
- Ejecuta desde `Android\`:
  ```powershell
  .\compilar.ps1
  ```
- Consulta [Android/LEEME.md](Android/LEEME.md) para más detalles y pruebas con `probar_media.py`.

</details>

---

## Créditos y licencias de terceros

Rifapru utiliza componentes de código abierto y bibliotecas oficiales:
- [yt-dlp](https://github.com/yt-dlp/yt-dlp)
- [FFmpeg y FFprobe](https://ffmpeg.org/)
- [Microsoft Edge WebView2](https://developer.microsoft.com/en-us/microsoft-edge/webview2/)
- [Node.js](https://nodejs.org/)
- [youtubedl-android](https://github.com/yausername/youtubedl-android) (Android)

Consulta los archivos de licencia en `motor/` y `Android/LICENCIAS.txt`.
