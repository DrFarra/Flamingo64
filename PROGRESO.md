# PROGRESO — Flamingo64 Launcher

> Estado durable del proyecto. Actualizar al terminar cada sesión.
> Última actualización: 2026-12-03

## Objetivo
Publicar un único `Flamingo64.exe` que prepare y ejecute GTA VI build Xbox Series 1.0.2.1 en
el PC objetivo: RTX 5070 12 GB, Ryzen 7 9800X3D y **16 GB de RAM**. El suelo es 30 fps
nativos con gráficos 1:1 de consola (Series X a 1440p, sin DLSS ni frame generation); Series S
a 1080p queda como refugio si los 16 GB aprietan. La meta es superar 60 fps nativos.

## No-objetivos
- No incluye el juego ni lo descarga.
- No modifica el build del juego.
- No exige 32 GB de RAM: el diseño es para 16 GB + page file de 40 GB.
- No usa DLSS ni frame generation en los presets nativos.
- No promete 60 fps en todas las escenas; el rendimiento real se mide en la máquina objetivo.

## Estado
### Hecho
- UI WPF completa (`src/Launcher/Ui.xaml`) y motor (`Core.cs`, `MainWindow.cs`, `Program.cs`).
- Compila con `csc.exe` de .NET Framework 4.8 sin SDK ni MSBuild.
- Capturas de las 7 páginas en `artifacts/screenshots/` y captura real con el juego detectado.
- Presets nativos (por defecto, Series X · 30):
  - Series X · 30 nativo: 1440p, DLSS off, 30 fps, `pc_memory=save`.
  - Series X · 60+ nativo: 1440p, DLSS off, sin límite, `pc_memory=save`.
  - Series S · 30 seguro: 1080p, DLSS off, 30 fps, `pc_memory=save`.
- Payload de 65,2 MB con Foxhound 0.8.3.5, Streamline 2.14.16, perfil 0.8.3, tablas BCPack
  y D3D12, sin `streamline\bin\x64\development`.
- Extracción probada en `artifacts/test-extract` y `artifacts/test-final`: 30 archivos,
  136,5 MB, hashes correctos, sin `development`.
- Detección real del juego probada: GTA VI 1.0.2.1, TitleId 7952987A, Scarlett, 12 RPFs,
  121,6 GB, `Valid=True`.
- `launcher.ini` probado con override `FLAMINGO64_FOXHOUND_INI`:
  preset Series X · 30: `resolution=1440`, `dlss=off`, `fps=title`, `pc_memory=save`,
  `framegen=0`; Series S: `resolution=1080`; Series X · 60+: `fps=none`.
- Contador de FPS y estadísticas en pantalla añadidos a Ajustes; se escriben como
  `fps_counter=on/off` y `stats=on/off` en `launcher.ini` (probado).
- El page file se elige preferentemente en SSD (`MSFT_PhysicalDisk.MediaType`); la página
  Equipo muestra si está en SSD o avisa si está en HDD. Umbral unificado en 45 GB libres.
- El cargador de perfil acepta `pipelines.bin` y avisa si falta `interface_canvas` o la lista
  de pipelines. Así se puede usar el perfil 0.8.3.5 (HUD a tamaño consola) cuando el usuario lo
  consiga, sin que el launcher lo sobrescriba.
- README, requisitos y avisos reescritos para el launcher único, con las cifras reales de
  Foxhound (26 ms/frame, ~20 fps a 1440p DLSS Balanced en su equipo de 32 GB).
- Release **v1.0.0** publicada en GitHub con `Flamingo64.exe` (68.618.752 bytes).
- Asset de la release descargado y verificado:
  SHA-256 `F95C948F45C00F97E76AC21F050B639CDB899C245C7BF29BFE12EF565948B20C`.
- El `.exe` descargado de la release arranca y genera captura correctamente.
- Release **v1.0.1** publicada con el preset Series X · 30 por defecto, contador de FPS y
  page file en SSD. Asset de 68.623.872 bytes, SHA-256
  `3811B83B23C58EA9749770BDEBA2A1D4D1817814366D09E9FD2C74EC7A657A31`, descargado de
  GitHub y arrancado en modo demo correctamente.
- Release **v1.0.2** publicada con la aclaración del HUD 1:1 y el cargador de perfil que
  acepta `pipelines.bin`. Asset de 68.625.408 bytes, SHA-256
  `3B24F4DCDC6995C5D2F78C7367E6CF4327B27B47D3F4EB8DBB117F8297A4FCCB`, descargado de
  GitHub y arrancado en modo demo correctamente.
- Payload verificado desde el `.exe` final: 30 archivos reales + marcador `.payload`,
  136,5 MiB, `Foxhound.exe` con el hash esperado.

### Siguiente
0. Si consigues el perfil 0.8.3.5, cárgalo en **Perfil → Elegir otros archivos** antes de
   medir: corrige el tamaño del HUD y añade la lista de pipelines. Sin él, el mundo es 1:1
   pero el HUD se ve algo más grande.
1. En la máquina objetivo (RTX 5070), ejecutar el flujo real: page file, `--prepare`,
   primer arranque y medir con el contador de FPS.
2. Medir Series X · 30 (1440p), Series X · 60+ (1440p sin límite) y Series S · 30 (1080p) en
   una zona con tráfico y vegetación. Documentar mediana y mínimo, no impresiones.
3. Si Series X · 30 baja de 30 de forma sostenida, dejar Series S 1080p como preset
   recomendado y anotar la cifra real. Si Series X · 60+ se acerca a 40-50, ese es el techo.
4. Opcional: probar `priority=above` y `water=nopatches` como experimentos separados, siempre
   midiendo; `water=nopatches` cambia el agua y rompe la paridad visual.

## Comandos
```powershell
# Compilar sin payload (iteración de UI)
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoPayload

# Crear payload desde el paquete local
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-payload.ps1 `
  -Source "<ruta>\Flamingo64\Para-PC-Objetivo\Foxhound"

# Compilar el ejecutable final con payload
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1

# Captura de una página en modo demo
Start-Process .\dist\Flamingo64.exe -ArgumentList '--demo --screenshot="C:\ruta\home.png" --page=home' -Wait

# Prueba de extracción en carpeta limpia (sin tocar %LOCALAPPDATA%)
$env:FLAMINGO64_HOME = "C:\ruta\test-extract"
$env:TMP = "C:\ruta\tmp"; $env:TEMP = "C:\ruta\tmp"
Start-Process .\dist\Flamingo64.exe
```

## Decisiones
- WPF sobre .NET Framework 4.8, compilado con `csc.exe`; XAML en runtime con `XamlReader`.
- Repo privado: el launcher embebe Foxhound, Streamline, perfil y tablas para que el usuario
  descargue un solo archivo.
- Foxhound sigue siendo el runner; el launcher solo orquesta.
- El page file se fija en 40960 MB y se configura con PowerShell elevado.
- `launcher.ini` se escribe en `%LOCALAPPDATA%\foxhound\launcher.ini`; para pruebas existe
  `FLAMINGO64_FOXHOUND_INI`.
- El payload se extrae en `%LOCALAPPDATA%\Flamingo64` (override: `FLAMINGO64_HOME`).

## Evidencia de verificación
- Repositorio: https://github.com/DrFarra/Flamingo64 (privado).
- Release actual: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.2.
- Release anterior: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.1.
- Release v1.0.0: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.0.
- `dist/Flamingo64.exe`: 65,4 MB con payload embebido, versión 1.0.2.0.
- SHA-256 del `.exe` v1.0.2: `3B24F4DCDC6995C5D2F78C7367E6CF4327B27B47D3F4EB8DBB117F8297A4FCCB`.
- SHA-256 del `.exe` v1.0.1: `3811B83B23C58EA9749770BDEBA2A1D4D1817814366D09E9FD2C74EC7A657A31`.
- SHA-256 del `.exe` v1.0.0: `F95C948F45C00F97E76AC21F050B639CDB899C245C7BF29BFE12EF565948B20C`.
- `Foxhound.exe` SHA-256: `67F7BD86701A588FD7DF55D333B9CB48776DAD85FB20CBC9618BA40C435E291A`.
- `victory.exe` SHA-256: `3006CBDEB0541705CB13C814BCB8D2392E6A08E4EB273222EB3535DB2DD62968`.
- Captura real: `artifacts/screenshots/live-ready.png` (juego detectado, componentes listos).
- La extracción de prueba usó `FLAMINGO64_HOME` dentro de `artifacts/` y no tocó `%LOCALAPPDATA%\Flamingo64` ni el `launcher.ini` real.
- El `.exe` v1.0.1 descargado de la release genera `artifacts/screenshots/release-1.0.1-downloaded.png`.
- El `.exe` v1.0.2 descargado de la release genera `artifacts/screenshots/release-1.0.2-downloaded.png`.

## Bloqueos / riesgos
- Este PC de desarrollo tiene Intel UHD (SM 6.5): no puede ejecutar el juego ni completar
  `--prepare`. La validación de FPS y shaders queda pendiente en la RTX 5070.
- Foxhound 0.8.3.5 documenta unos **26 ms por frame** de coste de su capa en gameplay y
  recomienda 30 fps con 16 GB; el modo 60 es experimental. En su equipo de pruebas (12 GB de
  VRAM y 32 GB de RAM), el perfil Series X a 1440p con DLSS Balanced dio unos **20 fps de
  mediana** y no mantuvo 30 en exteriores cargados. Con 16 GB avisa de paginación y tirones
  incluso en Series S. El preset de 30 a 1080p es el que tiene más margen.
- El perfil oficial 0.8.3.5 con `interface_canvas` y `pipelines.bin` no está incluido; se usa
  el perfil 0.8.3 validado. Con él, el mundo es 1:1 a 1440p pero el HUD se ve algo más grande.
  El perfil 0.8.3.5 se distribuye aparte en el Discord de Foxhound; README y REQUISITOS
  explican cómo copiarlo en `%LOCALAPPDATA%\Flamingo64\Foxhound` sin que el launcher lo
  sobrescriba.
- `--prepare` puede tardar 10–40 min y no se puede probar aquí.
- Series X · 30 a 1440p es el preset por defecto y el que busca la paridad 1:1 en el mundo; no
  está garantizado en todas las escenas con 16 GB y el HUD necesita el perfil 0.8.3.5. Series S ·
  30 a 1080p es el refugio.

## Archivos clave
- `src/Launcher/Ui.xaml` — interfaz.
- `src/Launcher/Core.cs` — detección, payload, configuración, page file.
- `src/Launcher/MainWindow.cs` — wiring y vistas.
- `src/Launcher/Program.cs` — entrada, `--demo`, `--screenshot`.
- `build.ps1` — compilación.
- `tools/build-payload.ps1` — empaquetado con carpeta `Foxhound\` en la raíz.
- `dist/Flamingo64.exe` — salida (no versionada).
