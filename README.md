<div align="center">

<img src="src/Rifapru.png" alt="Rifapru" width="128" />

# Rifapru

**Descargador rápido de video y audio para Windows y Android**

Descarga videos, música, listas de reproducción y subtítulos desde cientos de plataformas web en la máxima calidad disponible, con sesión integrada, interfaz limpia y sin anuncios.

![Versión](https://img.shields.io/badge/versi%C3%B3n-1.3.0-8A74F9?style=for-the-badge)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D6?style=for-the-badge&logo=windows&logoColor=white)
![Android](https://img.shields.io/badge/Android-10%2B-3DDC84?style=for-the-badge&logo=android&logoColor=white)

<br />

[![Descargar para Windows](https://img.shields.io/badge/Descargar%20para%20Windows-(.exe)-6C5CE7?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/PRUSHKAxPE/RIFAPRU/releases/latest/download/Rifapru-Setup-1.3.0-x64.exe)
&nbsp;&nbsp;
[![Descargar para Android](https://img.shields.io/badge/Descargar%20para%20Android-(.apk)-26A65B?style=for-the-badge&logo=android&logoColor=white)](https://github.com/PRUSHKAxPE/RIFAPRU/releases/latest/download/Rifapru-1.3.0.apk)

<sub>[Ver todos los lanzamientos (Releases)](https://github.com/PRUSHKAxPE/RIFAPRU/releases/latest)</sub>

</div>

---

## Capturas de pantalla

<div align="center">

### Windows
<img src="pruebas/interfaz.png" alt="Interfaz principal de Rifapru en Windows" width="49%" />
<img src="pruebas/audio.png" alt="Modo audio de Rifapru en Windows" width="49%" />

<br /><br />

### Android

| Inicio | Preferencias | Listas de reproducción | Selección de pistas |
| :---: | :---: | :---: | :---: |
| <img src="Android/capturas/inicio.jpg" alt="Inicio de Rifapru en Android" width="195" /> | <img src="Android/capturas/preferencias.jpg" alt="Preferencias y actualizaciones en Android" width="195" /> | <img src="Android/capturas/lista.jpg" alt="Lista de reproducción en Android" width="195" /> | <img src="Android/capturas/pistas.jpg" alt="Selección de pistas en Android" width="195" /> |
| <sub>Pantalla principal al abrir</sub> | <sub>Versión 1.3.0, actualizaciones y opciones</sub> | <sub>Vista general y «Guardar como álbum»</sub> | <sub>Marca o desmarca qué descargar</sub> |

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
- **Actualizaciones integradas desde GitHub:** avisa automáticamente cuando hay una nueva versión (y botón **Buscar actualizaciones** en Preferencias), con opción de **descargar e instalar dentro de la app** o **abrir en el navegador**.
- **Preferencias personalizables:** incluye la versión visible de la app y botones **Desmarcar todo / Marcar todo** para elegir exactamente qué casillas se marcan al abrir Rifapru.
- **Fondo interactivo y pantalla completa:** activa o desactiva los efectos visuales y usa `F11` en Windows.

---

## Novedades e historial de versiones

### Versión 1.3.0 *(actual)*
- **Actualizador integrado desde GitHub (Windows y Android):** avisa automáticamente cuando hay una nueva versión y añade el botón **Buscar actualizaciones** en **Preferencias**, con dos opciones: **Descargar e instalar aquí** o **Abrir en navegador**.
- **Solución al error `403` al descargar:** reutiliza los datos obtenidos durante el análisis para evitar una segunda consulta bloqueada (como ocurría de forma intermitente en TikTok), añade reintentos automáticos y muestra un mensaje más claro ante bloqueos temporales `403/429`.
- **Inicio de sesión web mejorado en Android:** modo escritorio (`PC` / `Móvil`) por defecto, acceso directo al login web sin desvíos a Play Store ni obligar a iniciar sesión con Google, y validación real de cookies de sesión.
- **Preferencias mejoradas:** muestra la versión instalada y botones **Desmarcar todo / Marcar todo** en Windows y Android.

<details>
<summary><strong>Ver versiones anteriores</strong></summary>

#### Versión 1.2.0
- Descargas más rápidas priorizando MP4 HTTP directo, descarga paralela de fragmentos (`-N 8`) y caché local.
- Visor integrado con sesión persistente para contenido con restricción de edad (+18) y exportación automática de cookies (corregido congelamiento en Windows).
- Soporte ampliado de espejos y respaldo público automático para X/Twitter (`fxtwitter`, `vxtwitter`, `fixupx`, `fixvx`, `twittpr`).
- Versión visible y botones **Desmarcar todo / Marcar todo** en Preferencias.

#### Versión 1.1.0
- Soporte para listas de reproducción como álbum, selección de pistas, subtítulos manuales/automáticos (SRT/VTT separados o incrustados) y recorte local `MM:SS` / `HH:MM:SS` con FFmpeg.
- Preferencias configurables y selector de pista de audio de origen.

#### Versión 1.0.0
- Lanzamiento inicial para Windows y Android con interfaz adaptable, descarga de video/audio y fondo interactivo.

</details>

<sub>[Ver todos los lanzamientos y archivos en Releases](https://github.com/PRUSHKAxPE/RIFAPRU/releases)</sub>

---

## Instalación

### Windows (10 versión 2004+ / 11 de 64 bits)
1. Pulsa **[Descargar para Windows (.exe)](https://github.com/PRUSHKAxPE/RIFAPRU/releases/latest/download/Rifapru-Setup-1.3.0-x64.exe)**.
2. Ejecuta `Rifapru-Setup-1.3.0-x64.exe`.
   - *Nota:* como el instalador no tiene firma digital comercial, Windows SmartScreen puede mostrar **«Windows protegió su PC»**. Pulsa **Más información → Ejecutar de todas formas**.
3. En el asistente puedes dejar marcada la casilla **«Crear un acceso directo en el escritorio»**.

### Android (10 o posterior)
1. Pulsa **[Descargar para Android (.apk)](https://github.com/PRUSHKAxPE/RIFAPRU/releases/latest/download/Rifapru-1.3.0.apk)** desde tu teléfono.
2. Abre el archivo descargado y concede permiso temporal para instalar apps desde tu navegador o gestor de archivos.
3. Si ya tenías una versión anterior de Rifapru, elige **Actualizar**. Incluye arquitecturas `arm64-v8a`, `armeabi-v7a` y `x86_64`.

---

## Verificación de archivos (SHA-256)

| Archivo | Tamaño | SHA-256 |
| --- | --- | --- |
| `Rifapru-Setup-1.3.0-x64.exe` | 421.48 MB | `25D37ECBAC51923C9470132BE48F1E948F5C995754A3D0B31C5664D069FAF540` |
| `Rifapru-1.3.0.apk` | 144.68 MB | `141AA199877BFB2BC4E75E8FE2B901F8A0E93F1C2812D92E7B41D05E1889DEA6` |

Puedes comprobar la suma en Windows PowerShell con:
```powershell
Get-FileHash .\Rifapru-Setup-1.3.0-x64.exe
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
