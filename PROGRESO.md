# PROGRESO — Flamingo64 Launcher

> Estado durable del proyecto. Actualizar al terminar cada sesión.
> Última actualización: 2026-12-04 (v1.0.12)

## Objetivo
Publicar un único `Flamingo64.exe` que prepare y ejecute GTA VI build Xbox Series 1.0.2.1 en
el PC objetivo: RTX 5070 12 GB, Ryzen 7 9800X3D y **16 GB de RAM**. El suelo es 30 fps
nativos con gráficos 1:1 de consola (Series X a 1440p, sin DLSS ni frame generation); Series S
a 1080p queda como refugio si los 16 GB aprietan. La meta es superar 60 fps nativos.

## No-objetivos
- No incluye el juego ni lo descarga.
- No modifica el build del juego.
- No exige 32 GB de RAM: el diseño es para 16 GB. El page file queda **gestionado por
  Windows** (sin 40 GB fijos); la reserva de 4 GB + tiles es solo un fallback.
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
  Equipo muestra si está en SSD o avisa si está en HDD. El archivo físico y la caché piden
  16 GiB libres en la unidad del launcher; si no llegan, el launcher avisa antes de preparar
  y ofrece elegir otra carpeta.
- **Laboratorio de memoria** (`tools/MemoryLab`): mide commit real de memoria privada,
  secciones de pagefile, secciones de archivo y ventanas por tiles. En 4 GiB: privada
  +4.084 MB, pagefile +4.107 MB, archivo −9 MB (ruido), tiles +15 MB con 271 MB de working
  set. Resultados y método en `docs/MEMORIA.md`; CSV en
  `artifacts/memorylab/results-20261203-173755.csv`.
- **Ahorro de memoria integrado**: `VICTORY_FILE_PHYSICAL=1` con carpeta en la caché del
  SSD, `VICTORY_RESIDENCY_LIMITED=1` con 32 GB o menos, interruptor experimental de
  `VICTORY_WINDOWS_TILED=1` y diagnóstico `VICTORY_MEMORY_MAP=1` en Ajustes.
- **Page file de 4 GB**: opción explícita en Equipo. Al aceptarla, activa las ventanas por
  tiles y avisa de que es experimental; el modo seguro de 40 GB se eliminó en v1.0.7 y el
  page file por defecto es el gestionado por Windows. El script ahora elimina page files de
  otras unidades para que el tamaño sea el elegido.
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
- Release **v1.0.6** publicada: los switches de memoria se escriben en `extra` de
  `launcher.ini` (Foxhound recrea el entorno de `victory.exe`), el modo 4 GB activa las
  ventanas por tiles y `Preparar y jugar` exige 52 GB comprometibles o el modo 16+4
  explícito. Asset verificado y arrancado en demo.
- Release **v1.0.7** publicada: se elimina la Fase A de 40 GB y el requisito de 52 GB.
  Asset de 68.660.736 bytes, SHA-256
  `DE9A34BD82FCBD17AA878491CE6F4B4BFECB2F5B217249E3FD9392AE37E4C342`, versión 1.0.7.0.
  Asset descargado de GitHub con el mismo tamaño y hash; arranca en modo demo.
  - `SysInfo` calcula `CommitReachGb` (RAM + lo que el page file podría crecer: 3x RAM o
    un octavo del disco, con el espacio libre real) y `MemoryReady` ya no exige 40 GB.
  - El page file por defecto es el de Windows; `PageFile.ConfigureManaged` lo devuelve a
    "gestionado" si estaba fijo o desactivado. El modo 4 GB + tiles sigue disponible como
    fallback y activa tiles solo.
  - `LaunchGame` ejecuta `victory.exe run "<juego>" --console series-x|series-s --execute`
    directamente: se salta la ventana de 52 GB y los diálogos de Foxhound. `--prepare`
    sigue usando `Foxhound.exe --prepare` (no muestra ese aviso).
  - `FoxhoundConfig.Environment` construye el entorno completo de victory (Base de
    Foxhound 0.8.3.5, resolución nativa, DLSS, fps, texturas, `pc_memory=save`, archivo
    físico, residencia limitada, tiles, mapa y `VICTORY_CONTROLS_FILE`). Se eliminan los
    `VICTORY_*` heredados antes de aplicarlo.
  - `EnsureControls` escribe el mapa de teclas por defecto de Foxhound (30 líneas) o usa
    `%LOCALAPPDATA%\foxhound\controls.txt` si el jugador ya lo personalizó.
  - Las tiles se activan solas con 20 GB de RAM o menos; el mapa de memoria queda opt-in.
  - UI y textos sin referencias a 40 GB; el botón principal es **Usar page file de Windows**.
- **v1.0.8** (publicada): perfil determinista, sello de fuentes de shaders y aviso de espacio.
  - `VICTORY_TITLE_PROFILE_DIR` y `VICTORY_BCPACK_TABLES` se fijan a la carpeta del launcher
    en el entorno directo y en `--prepare`; `OwnedExtra` impide que un `extra` viejo o manual
    los pise. Así el perfil incluido gana a un perfil antiguo instalado en
    `%LOCALAPPDATA%\foxhound\profiles`.
  - El sello de preparación incluye el SHA-256 de `profile.toml`, `bcpack-tables.bin` y
    `pipelines.bin`, más el marcador del payload. Cambiar cualquiera invalida `Prepared` al
    cargar y al guardar, sin esperar a otro arranque.
  - La extracción de componentes conserva un `profile.toml`, `bcpack-tables.bin` o
    `pipelines.bin` que ya existan (perfil 0.8.3.5 del jugador) y guarda los ajustes después
    de extraer, tanto al reparar como en la extracción inicial, para invalidar la preparación
    si el payload cambió.
  - Preflight de 10 GiB libres en la unidad de la caché antes de preparar o jugar: avisa,
    permite elegir otra carpeta o continuar, y cancela el arranque si se cierra el diálogo.
    La ruta de caché muestra el espacio libre y los diagnósticos lo incluyen. La v1.0.9
    sube el umbral a 16 GiB (10 de caché + 6 del archivo físico).
  - Pruebas: `test-direct-env.ps1`, `test-extra-config.ps1`, `test-profile-stamp.ps1` y
    `test-payload-preserve.ps1` en verde.
- **v1.0.9** (publicada): perfil comprobado contra el ejecutable real y auditoría de primer
  arranque.
  - `ShaderStamp` añade resolución, identidad del juego (carpeta, `.exe` y RPFs) e identidad
    de `victory.exe`: cambiar de copia o de build invalida la caché de shaders.
  - `ProfileCheck` ejecuta `victory.exe title-profile status "<exe>"` (30 s) y parsea el
    formato real de 0.8.3.5: `PROFILE loaded/not-loaded/refused`, `groups`, `tables`,
    `bcpack` y `exe=differs`. Antes de preparar avisa y ofrece Series S 1080p si faltan los
    grupos del preset; detecta AVX-512 ausente (`0xC000001D`) con mensaje propio.
  - La sonda real contra `Flamingo64\Juego\game_scarlett_master.exe` devolvió
    `PROFILE loaded ... | groups=frame_rate,native_output,scene_scale,upscaler_path |
    tables=ok | roles=19/22 | bcpack=ok | file=...\profile.toml`, sin `exe=differs`.
    El `victory.exe` de release contiene `title-profile`, `PROFILE loaded` y `not-loaded`.
  - `CommitReachWith` descuenta 8 GiB de reserva de disco y 16 GiB de caché cuando comparte
    volumen con el page file; `MemoryReady` exige 48 GB pero ya no bloquea: avisa y deja
    seguir. El page file gestionado por Windows no se toca. `CacheMinFreeGb` sube a 16.
  - `--prepare --game` recibe el `.exe` concreto, no la carpeta.
  - `FoxhoundConfig.Write` decide `VICTORY_FILE_PHYSICAL` con la misma sonda de escritura
    que el arranque directo y escribe `0` si falla (antes escribía siempre `1`, aunque
    `Environment` lo desactivara). `Environment` elimina una carpeta física heredada.
  - Extracción atómica (`.flamingo-tmp` + `File.Replace`/`File.Move`) y `KeepExisting`
    valida `profile.toml` y las tablas antes de conservarlos tras una extracción cancelada.
  - Una sola instancia (`Local\Flamingo64-Launcher`): la segunda restaura y enfoca la
    primera. `SetThreadExecutionState` evita suspender durante `--prepare`.
  - `ProcessRunner` usa UTF-8 y `taskkill /PID /T /F` al cancelar, agotar el tiempo o cerrar
    el launcher. `LaunchGame` conserva el código de salida, muestra el último `Error:` del
    log con una pista y evita la carrera de arranque/muerte. Al cerrar con el juego abierto
    ofrece minimizar para no dejar el tubo de salida sin lector.
  - Pruebas en verde: `test-direct-env.ps1`, `test-extra-config.ps1`,
    `test-profile-stamp.ps1`, `test-payload-preserve.ps1` y `test-profile-check.ps1`
    (parser, memoria, sonda física y roundtrip de `launcher.ini`).
  - Build v1.0.9: 68.681.216 bytes, SHA-256
    `FD7E954F755A56B574BC45A26726B5B20DEBAF927B2F839ACB8CD9DF5D3CCB6F`,
    versión `1.0.9.0`. El aviso de «preparado» ya no dice que DLSS no invalida la
    preparación: el sello incluye resolución, texturas, perfil y copia del juego.
    La pista de 30 fps dice «objetivo», no «estable», y el último error del log
    reconoce las líneas `ERROR` del runtime además de `Error:` y `panicked`.
  - Extracción limpia en `artifacts/extract-v109-final`: 31 archivos de payload
    (30 + `.payload`), 141.739.222 bytes, marcador `2`, `victory.exe`
    `60DC3819CC508102C46570D575651ED4014CAAF4E90509FE15989120CB3D3EB0`,
    `Foxhound.exe` `67F7BD86701A588FD7DF55D333B9CB48776DAD85FB20CBC9618BA40C435E291A`
    y perfil `921A8B44C1199099853BA724A25E4D96983AC4C412DD47C924D0FDDA708550BA`.
  - Demo: `artifacts/release-v109/release-demo.png` con el pie `v1.0.9`.
- **v1.0.10** (publicada): guardas de partida y errores accionables.
  - `GameRunning` consulta el proceso real: con el juego abierto se deshabilitan **Preparar y
    jugar** y **Preparar shaders**, y se bloquean reinstalar componentes, cambiar el perfil,
    tocar el page file y probar la GPU. `LaunchGame` vuelve a comprobar el proceso antes de
    arrancar para que no pueda haber dos partidas.
  - El botón principal muestra «JUEGO EN CURSO» mientras `_playing` está activo.
  - `CrashHint` cubre 1455 (page file/commit), `E_OUTOFMEMORY`, `device removed/hung`,
    `STATUS_IN_PAGE_ERROR`, fallo de inicialización de DLL, DLL de 32/64 bits, fail-fast y
    acceso denegado. `LastError` reconoce `Failed to allocate`, `out of memory`, `device
    removed` y `device hung`; si aparece `Failed to allocate`, el diálogo recomienda cerrar
    apps y usar Series S 1080p.
  - Build v1.0.10: 68.684.800 bytes, SHA-256
    `CA394DD14D944196D3D67F7558AC9CC9D9CE8D8FFDD6FA1859B7D67719E2594F`,
    versión `1.0.10.0`.
  - Pruebas: las cinco de artefacto en verde y sonda de reflexión de `CrashHint` con 10
    códigos (1455, `0x8007000E`, `0x887A0005`, `0x887A0006`, `0xC000001D`, `0xC0000006`,
    `0xC0000142`, `0xC000007B`, `0xC0000409`, `0x80070005`) en verde.
  - Demo: `artifacts/release-v110/release-demo.png` con el pie `v1.0.10`.
  - Release v1.0.10 publicada con el asset verificado y extracción limpia
    (`artifacts/extract-v110-release`); demo desde el asset idéntica a la de `dist`
    (SHA-256 `D35461D8421E3DDD3A438B70F1AD0CFFA12C9B965DC0ABD75F6C351CD64F0F35`).
- **v1.0.11** (publicada): el fallo al iniciar también da la pista de memoria.
  - `LaunchGame` extrae `Win32Exception.NativeErrorCode` y lo pasa a `CrashHint`: si
    `CreateProcess` falla con 1455 (sin memoria comprometible), el diálogo recomienda
    cerrar apps, dejar el page file gestionado y reiniciar, en vez de un aviso genérico.
  - `StartFailureHint` aísla la traducción y se prueba por reflexión con 1455, un error
    nativo sin pista y una excepción sin código nativo.
  - Build v1.0.11: 68.684.800 bytes, SHA-256
    `014B18982BE169DB8B85DDBBC64D0083ADAB920F74F436D08ACA84CC4D1B8287`,
    versión `1.0.11.0`.
  - Pruebas: las seis de artefacto en verde (las cinco anteriores más
    `test-start-hint.ps1`).
  - Demo: `artifacts/demo-v111` (inicio, equipo y juego) con el pie `v1.0.11`; demo desde
    el asset en `artifacts/release-v111/demo-asset/home.png`, idéntico al de `dist`.
- **v1.0.12** (publicada): runtime de Visual C++ y margen de disco.
  - `EnsureVcRuntime` comprueba `VCRUNTIME140.dll`, `VCRUNTIME140_1.dll` y `MSVCP140.dll`
    antes de la sonda del perfil, de `--prepare` y de instalar D3D12. Si faltan en
    `System32` o son más viejos que los del juego, los copia de la carpeta del juego; si no
    están en ningún sitio, da un error accionable con el enlace oficial.
  - La comparación usa las partes numéricas de la versión de archivo (las DLL traen
    «14.29.30157.0 built by: cloudtest»). Una copia de 0 bytes, sin versión o más vieja se
    repara; una copia válida más nueva se respeta.
  - Auditoría PE: `game_scarlett_master.exe` y sus DLL solo importan esas tres del runtime;
    `concrt140`, `vcomp140`, `vccorlib140` y los `msvcp140_*` no se referencian. La
    `MSVCP140` 14.44 de Windows solo usa símbolos que la `VCRUNTIME140` 14.29 del juego
    exporta, así que mezclar versiones no rompe la carga.
  - `InstallD3D12` recibe el `GameInfo` para poder copiar el runtime del juego también en
    ese camino. `StartFailureHint` reconoce los errores nativos 2/3 (archivo ausente o
    antivirus) y propone excluir `%LOCALAPPDATA%\Flamingo64` y reinstalar componentes.
  - `CacheMinFreeGb` 16 → 20 GiB: el archivo físico reserva 6,1 GiB enteros y la caché
    ~10 GB, con margen para preparar. Sigue siendo solo un aviso.
  - Build v1.0.12: 68.687.872 bytes, SHA-256
    `50E3F1C56248A9B843300F605A8E1C382914AB17CDE4B2C77DFCB71A6A95966C`,
    versión `1.0.12.0`.
  - Pruebas: siete de artefacto en verde; `test-vcruntime.ps1` cubre System32
    presente/ausente/viejo/nuevo, el juego real, destino viejo, destino de 0 bytes y destino
    sin versión. `test-start-hint.ps1` cubre 1455, 2 y 3.
  - Extracción limpia con `Payload.Extract`: `artifacts/extract-v112-final`, 31 archivos
    (30 + `.payload`), 141.739.221 bytes, marcador `2`, hashes idénticos al zip;
    `victory.exe` `60DC3819CC508102C46570D575651ED4014CAAF4E90509FE15989120CB3D3EB0`,
    `Foxhound.exe` `67F7BD86701A588FD7DF55D333B9CB48776DAD85FB20CBC9618BA40C435E291A`
    y perfil `921A8B44C1199099853BA724A25E4D96983AC4C412DD47C924D0FDDA708550BA`.
  - Demo: `artifacts/release-v112/demo` (inicio, equipo y juego) con el pie `v1.0.12`.
  - Release: tag `v1.0.12` sobre `e8c3fce`, publicada en
    https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.12. Asset descargado de GitHub:
    68.687.872 bytes, versión `1.0.12.0`, SHA-256
    `50E3F1C56248A9B843300F605A8E1C382914AB17CDE4B2C77DFCB71A6A95966C`; extracción
    limpia desde el asset en `artifacts/extract-v112-final` y demo
    `artifacts/release-v112/demo-asset` idéntica a la de `dist` (mismos SHA-256).

### Siguiente
1. Si consigues el perfil 0.8.3.5, cárgalo en **Perfil → Elegir otros archivos** antes de
   medir: corrige el tamaño del HUD y añade la lista de pipelines. Sin él, el mundo es 1:1
   pero el HUD se ve algo más grande. El procedimiento completo (page file gestionado,
   reserva 4 GB y 60 fps) está en `docs/VALIDACION.md`.
2. En la máquina objetivo (RTX 5070), ejecutar el flujo real: `--prepare`, primer arranque
   con el page file gestionado y medir con el contador de FPS. No debe aparecer ningún
   aviso de 52 GB ni pedir 40 GB. Después, solo si aparece `Failed to allocate`, repetir
   con 4 GB + ventanas por tiles + `VICTORY_MEMORY_MAP=1`, anotar el pico de commit de las
   7 categorías y comparar. Si sigue fallando, volver al page file gestionado y enviar el
   informe; no volver a 40 GB.
3. Medir Series X · 30 (1440p), Series X · 60+ (1440p sin límite) y Series S · 30 (1080p) en
   una zona con tráfico y vegetación. Documentar mediana y mínimo, no impresiones.
4. Si Series X · 30 baja de 30 de forma sostenida, dejar Series S 1080p como preset
   recomendado y anotar la cifra real. Si Series X · 60+ se acerca a 40-50, ese es el techo.
5. Opcional: probar `priority=above` y `water=nopatches` como experimentos separados, siempre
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
# No uses $HOME: es una variable reservada de PowerShell y la extracción
# acabaría en C:\Users\<usuario>.
$testHome = "C:\ruta\test-extract"
$env:FLAMINGO64_HOME = $testHome
$env:TMP = "C:\ruta\tmp"; $env:TEMP = "C:\ruta\tmp"
Start-Process .\dist\Flamingo64.exe

# Las cinco pruebas de artefacto
Get-ChildItem .\artifacts\test-*.ps1 | ForEach-Object {
  powershell -NoProfile -ExecutionPolicy Bypass -File $_.FullName
}
```

## Decisiones
- WPF sobre .NET Framework 4.8, compilado con `csc.exe`; XAML en runtime con `XamlReader`.
- Repo privado: el launcher embebe Foxhound, Streamline, perfil y tablas para que el usuario
  descargue un solo archivo.
- Foxhound sigue siendo el runtime; el launcher lanza `victory.exe` directamente y usa
  `Foxhound.exe --prepare` solo para traducir shaders y compilar pipelines.
- El page file queda **gestionado por Windows** por defecto: sin tamaño fijo, Windows lo
  amplía solo si el juego lo pide. No se reservan 40 GB. **4 GB + tiles** es un fallback
  explícito para `Failed to allocate`; `ConfigureManaged` devuelve el sistema a automático.
- Las páginas físicas del título van siempre a un archivo temporal del SSD
  (`VICTORY_FILE_PHYSICAL=1`): el laboratorio confirma que no suman commit.
- Las ventanas por tiles (`VICTORY_WINDOWS_TILED=1`) se activan solas con 20 GB de RAM o
  menos y también con el modo 4 GB; se pueden cambiar a mano en Ajustes.
- Los switches `VICTORY_*` se escriben en `extra` de `launcher.ini`: Foxhound recrea el
  entorno de `victory.exe` y solo reenvía esas líneas. Se conservan los que el jugador
  añada a mano. El lanzamiento directo usa el mismo `FoxhoundConfig.Environment`.
- `VICTORY_CONTROLS_FILE` apunta al `controls.txt` de Foxhound si existe; si no, se escribe
  el mapa por defecto (teclas WASD, ratón, mando). Sin él, victory arranca sin teclas.
- `VICTORY_RESIDENCY_LIMITED=1` se fuerza con 32 GB o menos para que el motor use los
  presupuestos pequeños aunque la detección falle.
- `launcher.ini` se escribe en `%LOCALAPPDATA%\foxhound\launcher.ini`; para pruebas existe
  `FLAMINGO64_FOXHOUND_INI`.
- El payload se extrae en `%LOCALAPPDATA%\Flamingo64` (override: `FLAMINGO64_HOME`).
- La v1.0.5 compiló `victory.exe` con `--profile dist` (LTO fat y `codegen-units=1`) y
  `target-cpu=znver5`. El perfil `release` normal no lleva LTO; usarlo dejaba rendimiento
  sobre la mesa. Las v1.0.7, v1.0.8 y v1.0.9 reutilizan ese mismo binario. Exige AVX-512
  (el 9800X3D lo tiene).
- Los tres cambios de E/S del archivo físico (preasignación, sin compresión, no indexado y
  prefetch de hasta 1 MiB) están documentados en `docs/PARCHE-VICTORY.md`, porque el fuente
  de Foxhound vive fuera del repo.
- Contraste con el fork privado `DrFarra/VIctory-private` (commit `86f0147`, 2026-12-03), que
  se probó en el mismo 9800X3D + RTX 5070 + 16 GB: usa page file **gestionado por Windows**
  (44 GB asignados, límite de commit 58,5 GiB) y no lo cambia; su `bcpack-tables.bin` es
  idéntico al incluido aquí (SHA-256 `1F1D4760…01C36B`). Su modo por defecto es Series S
  porque esa build aún mide ~16 fps en Series X y no es jugable; no se copia ese defecto:
  Flamingo64 mantiene Series X 1440p 30 como preset por defecto y Series S como reserva.

## Evidencia de verificación
- Repositorio: https://github.com/DrFarra/Flamingo64 (privado).
- Release actual (publicada): https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.11.
- Release anterior: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.10.
- Release v1.0.8: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.8.
- Release v1.0.7: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.7.
- Release v1.0.6: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.6.
- Release v1.0.5: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.5.
- Release v1.0.4: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.4.
- Release v1.0.3: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.3.
- Release v1.0.2: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.2.
- Release v1.0.1: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.1.
- Release v1.0.0: https://github.com/DrFarra/Flamingo64/releases/tag/v1.0.0.
- `dist/Flamingo64.exe`: 68.684.800 bytes con payload embebido, versión 1.0.11.0,
  SHA-256 `014B18982BE169DB8B85DDBBC64D0083ADAB920F74F436D08ACA84CC4D1B8287`.
- **v1.0.5**: asset de 68.644.352 bytes, SHA-256
  `2AB9036EFF69AC3F05630217970883773A2A9F79E895855499C5329A94AAB6DE`, descargado de
  GitHub con el mismo tamaño, versión 1.0.5.0 y hash; arranca en modo demo
  (`artifacts/screenshots/release-1.0.5-downloaded.png`).
- **v1.0.6**: asset de 68.644.352 bytes, SHA-256
  `E5B8B4089ED6D97B51E8A758DE6F37362E533EE3EB047935D32EFAC76421FA2D`, descargado de
  GitHub con el mismo tamaño, versión 1.0.6.0 y hash; arranca en modo demo
  (`artifacts/screenshots/release-1.0.6-downloaded.png`).
- **v1.0.7**: asset de 68.660.736 bytes, SHA-256
  `DE9A34BD82FCBD17AA878491CE6F4B4BFECB2F5B217249E3FD9392AE37E4C342`, descargado de
  GitHub con el mismo tamaño, versión 1.0.7.0 y hash; arranca en modo demo
  (`artifacts/release-v107/release-demo.png`).
- **v1.0.8**: asset de 68.663.296 bytes, SHA-256
  `BD8E744741F2CC79DE517D75FCD5C3CA054A1DC3A0A021CEF364D072B8374458`, descargado de
  GitHub con el mismo tamaño, versión 1.0.8.0 y hash; extracción limpia en
  `artifacts/extract-v108-release` (31 archivos, 141.739.222 bytes, `.payload` = 2) y
  arranque en modo demo (`artifacts/release-v108/release-demo.png`).
- **v1.0.9**: asset de 68.681.216 bytes, SHA-256
  `FD7E954F755A56B574BC45A26726B5B20DEBAF927B2F839ACB8CD9DF5D3CCB6F`, descargado de
  GitHub con el mismo tamaño, versión 1.0.9.0 y hash; extracción limpia en
  `artifacts/extract-v109-release` (33 archivos totales, 141.739.806 bytes; 31 de payload,
  141.739.222 bytes; `.payload` = 2; sin carpeta `development`) y arranque en modo demo desde el asset
  descargado (`artifacts/release-v109/release-demo-asset.png`, SHA-256
  `1D695AE24F4EB9D1C25EDE25CFDB72278CCA3E6972D14B580674B5649D4FD234`, idéntico al demo
  de `dist`).
- **v1.0.10**: asset de 68.684.800 bytes, SHA-256
  `CA394DD14D944196D3D67F7558AC9CC9D9CE8D8FFDD6FA1859B7D67719E2594F`, descargado de
  GitHub con el mismo tamaño, versión 1.0.10.0 y hash; extracción limpia en
  `artifacts/extract-v110-release` (33 archivos totales, 141.739.806 bytes; 31 de payload,
  141.739.222 bytes; `.payload` = 2; sin carpeta `development`; mismos hashes de
  `victory.exe`, `Foxhound.exe`, perfil y tablas que v1.0.9) y arranque en modo demo desde el
  asset descargado (`artifacts/release-v110/release-demo-asset.png`, SHA-256
  `D35461D8421E3DDD3A438B70F1AD0CFFA12C9B965DC0ABD75F6C351CD64F0F35`, idéntico al demo
  de `dist`; el OCR del pie lee «v 1.0.1C · por DrFarra» por el tamaño de la fuente).
- **v1.0.11**: asset de 68.684.800 bytes, SHA-256
  `014B18982BE169DB8B85DDBBC64D0083ADAB920F74F436D08ACA84CC4D1B8287`, descargado de
  GitHub con el mismo tamaño, versión 1.0.11.0 y hash; extracción limpia en
  `artifacts/extract-v111-release` (33 archivos totales, 141.739.806 bytes; 31 de payload,
  141.739.222 bytes; `.payload` = 2; sin carpeta `development`; mismos hashes de
  `victory.exe`, `Foxhound.exe`, perfil y tablas que v1.0.9/v1.0.10) y arranque en modo demo
  desde el asset descargado (`artifacts/release-v111/demo-asset/home.png`, SHA-256
  `9184529DE392F61144BA1543837361BAAF47C2034F0499B43AF4F4E0471C54E2`, idéntico al demo
  de `dist`).
- Launcher **v1.0.8**: extracción limpia en `artifacts/extract-v108-final`: 31 archivos
  (30 + marcador), 141.739.222 bytes, `.payload` = 2, mismos hashes que v1.0.7
  (`victory.exe` `60DC3819…3D3EB0`).
- Launcher **v1.0.9**: extracción limpia en `artifacts/extract-v109-final`: 31 archivos
  (30 + marcador), 141.739.222 bytes, `.payload` = 2, `victory.exe`
  `60DC3819CC508102C46570D575651ED4014CAAF4E90509FE15989120CB3D3EB0`; demo en
  `artifacts/release-v109/release-demo.png`. Las cinco pruebas de artefacto en verde
  (`test-direct-env`, `test-extra-config`, `test-profile-stamp`, `test-payload-preserve`,
  `test-profile-check`).
- Launcher **v1.0.7**: extracción limpia en `artifacts/extract-v107-release`: 31 archivos
  (30 + marcador), 141.739.222 bytes, `.payload` = 2, `victory.exe` `60DC3819…3D3EB0`,
  `Foxhound.exe` `67F7BD86…E291A` y perfil `921A8B44…550BA`.
- Launcher **v1.0.6**: extracción limpia en `artifacts/test-extract-v106-final`: 30 archivos,
  141.739.221 bytes, `.payload` = 2, `victory.exe` `60DC3819…3D3EB0`, `Foxhound.exe`
  `67F7BD86…E291A` y perfil `921A8B44…550BA`.
- Prueba de `extra` (`artifacts/test-extra-config.ps1`): 16 GB escribe archivo físico,
  residencia limitada, tiles y mapa; 64 GB omite la residencia limitada; el switch manual
  `VICTORY_CUSTOM=1` se conserva. Resultado: `TODO OK`.
- Auditoría de tiles: `Shadow::drop` devuelve cada tile al pool (y desmapea si el buffer
  sigue referenciado), `tilepool::put_back` libera los heaps vacíos dejando uno de repuesto
  y `release_reserves` devuelve las reservas a los 10 s o al soltar la ventana. Sin fuga en
  el código; el laboratorio ya había medido +15 MB de commit.
- SHA-256 del `.exe` v1.0.2: `3B24F4DCDC6995C5D2F78C7367E6CF4327B27B47D3F4EB8DBB117F8297A4FCCB`.
- SHA-256 del `.exe` v1.0.1: `3811B83B23C58EA9749770BDEBA2A1D4D1817814366D09E9FD2C74EC7A657A31`.
- SHA-256 del `.exe` v1.0.0: `F95C948F45C00F97E76AC21F050B639CDB899C245C7BF29BFE12EF565948B20C`.
- `Foxhound.exe` SHA-256: `67F7BD86701A588FD7DF55D333B9CB48776DAD85FB20CBC9618BA40C435E291A`.
- `victory.exe` AVX2 oficial (pruebas en el i5): `3006CBDEB0541705CB13C814BCB8D2392E6A08E4EB273222EB3535DB2DD62968`.
- `victory.exe` embebido Zen 5: `60DC3819CC508102C46570D575651ED4014CAAF4E90509FE15989120CB3D3EB0`.
- Captura real: `artifacts/screenshots/live-ready.png` (juego detectado, componentes listos).
- La extracción de prueba usó `FLAMINGO64_HOME` dentro de `artifacts/` y no tocó `%LOCALAPPDATA%\Flamingo64` ni el `launcher.ini` real.
- El `.exe` v1.0.1 descargado de la release genera `artifacts/screenshots/release-1.0.1-downloaded.png`.
- El `.exe` v1.0.2 descargado de la release genera `artifacts/screenshots/release-1.0.2-downloaded.png`.
- Laboratorio de memoria (2026-12-03): `MemoryLab.exe --full` con 4 GiB por prueba.
  Privada +4.084,6 MB de commit; pagefile +4.107,2 MB; archivo −8,6 MB (ruido); archivo
  sparse −1,6 MB; tiles +15,4 MB y 270,8 MB de working set. CSV:
  `artifacts/memorylab/results-20261203-173755.csv`. Detalle en `docs/MEMORIA.md`.
- **v1.0.4 compilada con payload**: 68.635.648 bytes, versión 1.0.4.0, SHA-256
  `1405B28FAF7025A12DA9B92550BFB26D311DEFFC7A64AF0D8E1898636A3E6BEE`.
  Incluye «Guardar informe» (ZIP con diagnóstico, ajustes, launcher.ini y últimos logs de
  Foxhound), versión dinámica en el diagnóstico y el modo 16+4 limitado a equipos de ≤20 GB.
- **v1.0.5 compilada**: `victory.exe` reconstruido desde el fuente 0.8.3.5 con
  `target-cpu=znver5` y `--profile dist` (LTO fat, `codegen-units=1`): 12.091.392 bytes,
  SHA-256 `60DC3819CC508102C46570D575651ED4014CAAF4E90509FE15989120CB3D3EB0`. Incluye los
  cambios de E/S para la BX500 de `docs/PARCHE-VICTORY.md`.
- Launcher **v1.0.5**: 68.644.352 bytes, versión 1.0.5.0, SHA-256
  `2AB9036EFF69AC3F05630217970883773A2A9F79E895855499C5329A94AAB6DE`. Extracción en
  carpeta limpia: 30 archivos, 141.739.221 bytes, marcador `.payload` = 2 y `victory.exe`
  con el hash LTO.
- Verificación del port: la variante v3 (misma fuente, sin AVX-512) ejecuta `inspect` sobre
  `game_scarlett_master.exe` con **96 líneas idénticas** al `victory.exe` oficial 0.8.3. El
  binario Zen 5 termina en el i5 de desarrollo con `0xC000001D`, prueba de que usa AVX-512.
- Workflow `.github/workflows/build-victory.yml` + `tools/patches/foxhound-io.patch`:
  compila el Zen 5 con LTO en GitHub Actions desde el tag `v0.8.3.5` y el parche
  reproducible (aplicado sobre un clon limpio: archivo idéntico, mismo SHA-256).
- **v1.0.3** (histórica): 68.633.088 bytes, SHA-256
  `CA41D8550324A996244AFFC72E93626DE1FD8EE227715950467DD96F15056E62`.
- Extracción de v1.0.3 en carpeta limpia: 31 archivos, 143.161.046 bytes (136,5 MiB);
  `Foxhound.exe` `67F7BD86…E291A`; perfil `921A8B44…550BA`.
- Ajustes nuevos verificados por roundtrip: `memory_tiled=1` y `memory_map=1` se guardan
  y se releen. Capturas demo de Equipo y Ajustes en
  `artifacts/screenshots/demo-system-v103b.png` y `demo-settings-v103b.png`; inicio en
  `final-home-v103.png`.

## Bloqueos / riesgos
- Este PC de desarrollo tiene Intel UHD (SM 6.5): no puede ejecutar el juego ni completar
  `--prepare`. La validación de FPS y shaders queda pendiente en la RTX 5070.
- El `victory.exe` de la v1.0.5 exige AVX-512; en este i5 termina con `0xC000001D`. Es
  esperado: el 9800X3D sí lo tiene. En un CPU sin AVX-512 hay que usar la v1.0.4.
- El workflow con Rust 1.98.1 compila el runner, pero no reproduce byte a byte el binario
  local: produce 12.111.872 bytes y SHA-256 `A61AA8DB…0B708F`, frente a los 12.091.392
  bytes y `60DC3819…3D3EB0` embebidos. La v1.0.6 mantiene el `victory.exe` de la v1.0.5;
  el binario del workflow no se ha ejecutado en la máquina objetivo.
- El laboratorio demuestra el ahorro de commit de archivo y tiles, pero **no** demuestra
  que el juego completo quepa en 20 GB: los allocators y uploads privados de Foxhound
  siguen contando. El modo 4 GB debe probarse en la RTX 5070 con `VICTORY_MEMORY_MAP=1`.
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
- `tools/MemoryLab/MemoryLab.cs` — banco de pruebas de commit, archivo y tiles.
- `docs/MEMORIA.md` — método y resultados del laboratorio de memoria.
- `docs/PARCHE-VICTORY.md` — cambios de E/S del `victory.exe` y cómo recompilarlo.
- `dist/Flamingo64.exe` — salida (no versionada).
