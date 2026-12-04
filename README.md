# Flamingo64

**Launcher único para ejecutar GTA VI (build Xbox Series 1.0.2.1) en PC con Foxhound.**

Flamingo64 es un `.exe` que prepara el equipo y arranca el juego. No hay scripts que ejecutar
ni archivos que buscar: el launcher detecta el hardware y la carpeta del juego, instala el
runtime incluido, configura la memoria, prepara los shaders y lanza GTA VI.

> Repositorio **privado**. El ejecutable incluye Foxhound 0.8.3.5, NVIDIA Streamline 2.14.16,
> el perfil 0.8.3 (`profile.toml` + `bcpack-tables.bin`) y el runtime D3D12 para Windows 10.
> No incluye el juego ni archivos del juego. Usa una copia que poseas legalmente.

---

## Tu PC objetivo

| Componente | Valor |
|---|---|
| CPU | Ryzen 7 9800X3D |
| GPU | NVIDIA RTX 5070 12 GB |
| RAM | **16 GB** |
| Sistema | Windows 11 x64 |
| Almacenamiento | SSD con el juego + 20 GB libres (Crucial BX500 SATA en el PC objetivo) |
| Page file | **Gestionado por Windows** (sin tamaño fijo, sin 40 GB); 4 GB + tiles solo como reserva |

El launcher está pensado para **16 GB**, no para 32. Foxhound retiene entre 22 y 27 GB y una
partida puede llegar a ~48 GB sin los ahorros. La v1.0.7 **no exige un page file de 40 GB**:
deja el page file en manos de Windows (sin tamaño fijo, crece solo si hace falta) y se apoya
en dos ahorros: las páginas físicas del título van a un archivo temporal del SSD
(`VICTORY_FILE_PHYSICAL`) y las ventanas usan tiles solo para las páginas usadas
(`VICTORY_WINDOWS_TILED`, activadas solas con 20 GB de RAM o menos). El laboratorio
`tools/MemoryLab` confirma que 4 GiB respaldados por archivo añaden ~0 de commit frente a
~4,1 GB de una sección de pagefile; los detalles están en `docs/MEMORIA.md`.

La v1.0.7 lanza `victory.exe` directamente, así que la ventana de Foxhound que avisaba de
52 GB comprometibles ya no aparece. La preparación de shaders sigue usando `Foxhound.exe
--prepare`, que no muestra ese aviso. Si el juego se cerrara con `Failed to allocate` (no
debería con el page file gestionado), **Equipo** ofrece un page file fijo de 4 GB como
reserva; nunca pide 40 GB. El page file debe estar en un **SSD** y conviene cerrar el
navegador y las apps de fondo antes de jugar.

En la **Crucial BX500** (SATA, sin DRAM) un pagefile de decenas de GB es el peor caso:
paginar contra esa unidad produce tirones. Por eso el modo por defecto ya no reserva 40 GB:
Windows amplía el archivo solo si el juego lo pide, y los ahorros de archivo físico y tiles
mantienen el uso real bajo. La v1.0.5 preasigna el archivo físico, desactiva su compresión
NTFS, lo excluye del indexador y agrupa las lecturas en bloques de hasta 1 MiB
(`docs/MEMORIA.md`). La v1.0.6 corrigió que los switches de memoria no llegaban a
`victory.exe` y que el modo 4 GB podía arrancar sin tiles. La v1.0.7 quita la Fase A de
40 GB y el aviso de 52 GB. La v1.0.8 fija el perfil incluido frente a perfiles viejos
instalados, detecta cambios de perfil o tablas y avisa si a la caché le faltan 16 GB.
La v1.0.9 comprueba el perfil contra el ejecutable real antes de preparar (salida 1440p,
DLSS y límite de FPS), propone Series S 1080p si falta algún grupo, verifica que el archivo
físico se pueda escribir tanto en el arranque directo como en `--prepare` y evita que dos
instancias del launcher se pisen. Si el juego termina con un código de error, muestra el
último error del registro en lugar de cerrarse sin explicación. La v1.0.10 bloquea lanzar
otra partida, preparar shaders o cambiar el page file mientras el juego está abierto, y
traduce los errores más comunes (1455, `device removed`, `out of memory`) a una acción
concreta. La v1.0.11 aplica esa misma pista cuando Windows ni siquiera puede crear el
proceso de `victory.exe` por falta de memoria comprometible (error 1455 al iniciar).
La v1.0.12 copia `VCRUNTIME140.dll`, `VCRUNTIME140_1.dll` y `MSVCP140.dll` de la carpeta
del juego si Windows no las trae o son más viejas, para que `victory.exe` y el juego
arranquen en un Windows recién instalado.

## Descarga y uso

1. Entra en [Releases](https://github.com/DrFarra/Flamingo64/releases/latest) y descarga
   `Flamingo64.exe` (**v1.0.12** o posterior). De la v1.0.7 a la v1.0.12 se usa un `victory.exe`
   compilado para Zen 5 (AVX-512); si cambias de CPU, usa la v1.0.4, que es genérica.
2. Ejecútalo. Al no estar firmado, Windows puede mostrar SmartScreen:
   **Más información → Ejecutar de todas formas**.
3. Pulsa **Examinar** y elige la carpeta que contiene `game_scarlett_master.exe` y los `.rpf`.
4. Pulsa **Preparar y jugar**.
   - La primera vez extrae los componentes en `%LOCALAPPDATA%\Flamingo64`.
   - Si Windows tiene el page file desactivado o demasiado pequeño, el launcher ofrece
     dejarlo **gestionado por Windows** (sin tamaño fijo y sin 40 GB). Solo entonces pide
     permisos de administrador y un reinicio. En el caso normal no hay que tocar nada.
   - La primera preparación de shaders puede tardar entre 10 y 40 minutos.
   - Si actualizas desde una versión anterior, la primera vez puede volver a preparar los
     shaders (una sola vez) para asegurar que usa el perfil incluido.
   - Cuando termina, el juego arranca con el preset elegido. El launcher ejecuta
     `victory.exe` directamente, sin la ventana de 52 GB de Foxhound.
   - Mientras el juego está abierto, el botón principal queda deshabilitado: no se puede
     lanzar una segunda partida ni preparar shaders por accidente. Cierra el juego primero.
5. Los siguientes arranques son rápidos: abre el launcher y pulsa **Preparar y jugar**.

## Presets nativos (sin DLSS ni frame generation)

Los tres presets por defecto son **nativos**. No usan DLSS, FSR ni frame generation.

| Preset | Resolución | Upscaling | Límite | Memoria |
|---|---|---|---|---|
| **Series X · 30 nativo** | 1440p | Ninguno | 30 fps | Ahorrar memoria |
| **Series X · 60+ nativo** | 1440p | Ninguno | Sin límite | Ahorrar memoria |
| **Series S · 30 seguro** | 1080p | Ninguno | 30 fps | Ahorrar memoria |

- **Series X · 30 nativo** es el preset recomendado para tu objetivo: perfil Series X a 1440p
  nativo, 30 fps y sin trucos. El mundo se renderiza 1:1 con consola; con el perfil 0.8.3
  incluido, el HUD y los menús se dibujan a 1440p y se ven algo más grandes (ver abajo). Si los
  16 GB provocan tirones, baja al de Series S.
- **Series X · 60+ nativo** mantiene el mismo perfil y quita el límite. Es el modo para buscar
  el máximo rendimiento, no una garantía de 60.
- **Series S · 30 seguro** baja a 1080p y es el que tiene más margen para la paginación con
  16 GB. Menos detalle, misma base.
- En **Ajustes** puedes cambiar resolución, límite de FPS, texturas, memoria y activar el
  contador de FPS. Las opciones de DLSS siguen disponibles, pero **no forman parte de los
  presets nativos**.

### Qué esperar de verdad

Foxhound 0.8.3.5 documenta que su capa de compatibilidad cuesta unos **26 ms por frame** en
gameplay. Eso pone un techo de unos 38 fps antes de contar el trabajo de la GPU. En su equipo
de pruebas (RTX de 12 GB y **32 GB de RAM**), el perfil Series X a 1440p con DLSS Balanced dio
unos **20 fps de mediana** y no mantuvo 30 en escenas exteriores cargadas. Con 16 GB de RAM,
Foxhound avisa de paginación y tirones incluso en Series S.

Tu 9800X3D y tu RTX 5070 son más rápidos que ese equipo de pruebas, y por eso el launcher
mantiene el preset de 60+ como objetivo. Pero **no se puede prometer 60 fps**: el límite es el
runtime, no la tarjeta. El preset de 1440p a 30 es el que se ve 1:1 con consola en el mundo (el
HUD necesita el perfil 0.8.3.5); el de 1080p a 30 es el que tiene más margen si los 16 GB aprietan;
el de 1440p sin límite es el intento de 60, a costa de bajar de 30 en escenas cargadas.

El build Zen 5 de la v1.0.5 y el prefetch del archivo físico reducen el coste del runtime y
la E/S pequeña, pero **no cambian el techo de Foxhound**: la medición real en la RTX 5070 es
la que decide. El procedimiento está en [`docs/VALIDACION.md`](docs/VALIDACION.md).

### HUD y perfil 0.8.3.5

El perfil incluido es el **0.8.3**. Foxhound 0.8.3.5 puede usar un perfil más nuevo que mantiene
el HUD y los menús en el lienzo 4K de consola a 1440p y añade `pipelines.bin` para compilar los
pipelines antes del primer arranque. Ese perfil no viene en el zip de Foxhound: se entrega aparte
en su Discord (<https://discord.gg/MTtk4eYgBS>).

Si lo consigues, copia sus tres archivos (`profile.toml`, `bcpack-tables.bin` y `pipelines.bin`)
en `%LOCALAPPDATA%\Flamingo64\Foxhound` o cárgalo desde **Perfil → Elegir otros archivos**. El
launcher respeta los archivos que ya existen, no los sobrescribe al reparar componentes y fija
la carpeta del perfil para que un perfil viejo instalado en `%LOCALAPPDATA%\foxhound\profiles`
no pueda ganar al incluido. Si cambias el perfil, las tablas o la lista de pipelines, detecta
el cambio y vuelve a preparar los shaders en el siguiente arranque. Sin ese perfil, el mundo
sigue siendo 1:1, pero el HUD se ve algo más grande.

### Cómo medir los FPS

1. Abre **Ajustes → Diagnóstico en pantalla**.
2. Activa **Contador de FPS** y, si quieres ver memoria y tiempo de frame, **Estadísticas**.
3. Pulsa **Preparar y jugar**. Los ajustes se aplican en ese arranque.
4. Camina por una zona con tráfico y vegetación y compara los tres presets: Series X · 30,
   Series X · 60+ y Series S · 30.

Si el contador baja de 30 de forma sostenida con Series X · 30, prueba Series S · 30 a 1080p.
Si con Series X · 60+ se acerca a 40-50, ese es el techo real de tu equipo. Los números mandan
sobre cualquier estimación.

## Qué instala y dónde

| Ruta | Contenido |
|---|---|
| `%LOCALAPPDATA%\Flamingo64\Foxhound\` | Foxhound, `victory.exe`, perfil, tablas y Streamline |
| `%LOCALAPPDATA%\Flamingo64\Cache\` | Caché de shaders y pipelines |
| `%LOCALAPPDATA%\Flamingo64\logs\` | Registro del launcher y errores |
| `%LOCALAPPDATA%\foxhound\launcher.ini` | Configuración que lee Foxhound |

El launcher no modifica los archivos del juego. Solo escribe su propia configuración y, si
le das permiso, el page file de Windows.

## Requisitos reales

- **Juego:** build Xbox Series **1.0.2.1**, con `game_scarlett_master.exe`,
  `MicrosoftGame.Config` y al menos 5 archivos `.rpf`. TitleId `7952987A`,
  `TargetDeviceFamily="Scarlett"`.
- **GPU:** NVIDIA RTX 20/30/40/50, Radeon RX 6000+ o Intel Arc con Shader Model 6.6 y mesh
  shaders. Una GPU integrada Intel UHD no sirve.
- **Driver NVIDIA:** 570 o superior para RTX 50.
- **Memoria:** 16 GB de RAM. El page file queda **gestionado por Windows** (sin 40 GB fijos);
  si Windows lo tiene desactivado, el launcher ofrece activarlo. Foxhound recomienda 32 GB;
  con 16 GB puede haber paginación, pero ya no hace falta reservar 40 GB. El launcher avisa
  si el page file está en un HDD.
- **Espacio:** el juego más unos 20 GB libres para la caché y el archivo de páginas físicas
  (Foxhound documenta ~10 GB de caché; el archivo físico reserva 6,1 GiB enteros y hay que
  dejar margen para la preparación). Si la unidad de la caché no llega, el launcher avisa
  antes de preparar y ofrece elegir otra carpeta. No se reservan 40 GB de page file.
- **Visual C++ 2015-2022 x64:** `victory.exe` usa `VCRUNTIME140.dll` y
  `VCRUNTIME140_1.dll`; el ejecutable del juego y varias de sus DLL usan `MSVCP140.dll`.
  Si Windows no los tiene o su versión es más vieja que la del juego, el launcher los copia
  de la carpeta del juego (que ya los incluye); si tampoco están allí, pide instalar el
  redistribuible oficial antes de arrancar.
- **Windows 10:** el launcher incluye `D3D12Core.dll`; en Windows 11 se usa el runtime del
  sistema.

## Primer arranque

1. El launcher comprueba Windows, CPU, GPU, RAM, page file y espacio.
2. Extrae Foxhound, Streamline, el perfil y las tablas de forma atómica (un archivo a medias
   de una extracción cancelada se reemplaza).
3. Escribe `launcher.ini` con el preset nativo.
4. Comprueba el perfil contra el `game_scarlett_master.exe` real y avisa si el preset no
   puede aplicarse; si falta soporte de 1440p, DLSS o límite de FPS, ofrece Series S 1080p.
5. Solo si el page file está desactivado o es demasiado pequeño, ofrece dejarlo gestionado
   por Windows y pide reiniciar.
6. Ejecuta `Foxhound.exe --prepare` para traducir shaders y compilar pipelines.
7. Lanza `victory.exe run "<juego>" --console series-x --execute` directamente, sin la
   ventana de 52 GB de Foxhound.

La traducción de shaders es la parte lenta: unos **26.700 shaders** la primera vez. No es un
cierre ni un congelamiento; el launcher muestra el progreso y el registro.

## Problemas frecuentes

| Síntoma | Causa probable | Solución |
|---|---|---|
| “GPU no compatible” | GPU sin Shader Model 6.6 | Usa la RTX 5070; no arranques con la integrada. |
| “Memoria justa” | Page file desactivado o muy pequeño | Pulsa **Usar page file de Windows** y reinicia. No hacen falta 40 GB. |
| Tirones al caminar o conducir | 16 GB paginando | Page file en SSD, cierra apps de fondo y prueba Series S 1080p. |
| Se cierra al cargar la ciudad | Page file desactivado | Deja que Windows gestione el page file y reinicia. |
| Error 1455 | Windows se quedó sin memoria comprometible | Cierra el navegador y las apps de fondo, deja el page file en Windows y reinicia. |
| `Failed to allocate` | La memoria privada del layer no cabe | Prueba **Page file de 4 GB (experimental)** con ventanas por tiles; si sigue, vuelve a **Usar page file de Windows**. |
| `device removed` / `device hung` | Driver o overclock inestable | Actualiza el driver, cierra overlays y prueba Series S 1080p. |
| "El juego ya está abierto" | Ya hay una partida en curso | Ciérrala antes de preparar otra; el botón principal se deshabilita solo. |
| Primer arranque muy lento | Shaders sin traducir | Espera; solo pasa la primera vez. |
| DLSS no aparece | Streamline no instalado | Reinstala componentes; el preset nativo no lo necesita. |
| El juego no arranca | Falta la carpeta o la build no es 1.0.2.1 | Revisa **Juego** y **Registro**. |
| "Falta el runtime de Visual C++ 2015-2022 x64" | Windows sin el redistribuible y el juego sin esas DLL | Instala `https://aka.ms/vs/17/release/vc_redist.x64.exe` o reinstala los componentes desde una carpeta de juego completa. |
| `victory.exe` desaparece o no se encuentra | Antivirus lo puso en cuarentena | Añade una exclusión para `%LOCALAPPDATA%\Flamingo64` y pulsa **Reinstalar componentes**. |
| "El perfil no puede aplicar todo el preset" | Perfil de otra copia o sin grupos 1440p/DLSS/30 fps | Acepta **Series S 1080p** o carga el perfil 0.8.3.5 en **Perfil**. |
| "Flamingo64 ya está abierto" | Dos instancias del launcher | Usa la ventana que ya está abierta; la segunda se cierra sola. |

Si algo falla, abre **Registro → Guardar informe**. Crea un ZIP en el escritorio con el
diagnóstico del equipo, los ajustes y los últimos registros de Foxhound; adjúntalo al reporte.
La prueba pendiente en la RTX 5070 (page file gestionado, primer `--prepare`, Series X 1440p
30, Series S 1080p y consumo real) está detallada en [`docs/VALIDACION.md`](docs/VALIDACION.md).

El registro completo está en `%LOCALAPPDATA%\Flamingo64\logs\`.

## Compilar desde el código

Requisitos: Windows con .NET Framework 4.8 y `csc.exe` (viene con Windows).

```powershell
# Interfaz, sin payload (iteración rápida)
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoPayload

# Paquete de componentes desde una carpeta Foxhound validada
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build-payload.ps1 `
  -Source "C:\ruta\a\Foxhound"

# Ejecutable final con el payload embebido
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

El resultado es `dist\Flamingo64.exe`. El payload y el `.exe` no se versionan; se adjuntan a
la release.

## Créditos y licencia

- **Foxhound** — [readmet3xt-lab](https://github.com/readmet3xt-lab/foxhound), GPL-3.0-or-later.
- **VIctory** — Marvisak y colaboradores, GPL-3.0-or-later.
- **NVIDIA Streamline** — NVIDIA, licencia RTX SDK.
- **Microsoft GDK / BCPack** — Microsoft.
- **GTA VI** — Rockstar Games / Take-Two Interactive.

Flamingo64 aporta el launcher, el empaquetado y la configuración. No reclama la autoría de
Foxhound ni de VIctory. Ver [NOTICE.md](NOTICE.md) y [LICENSE](LICENSE).
