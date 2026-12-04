# Requisitos

Flamingo64 es un launcher para GTA VI build Xbox Series 1.0.2.1 sobre Foxhound. Esta página
resume lo que necesita el equipo para que el launcher pueda dejar el juego listo.

## Hardware objetivo

| Componente | Valor | Nota |
|---|---|---|
| CPU | Ryzen 7 9800X3D (x64 con AVX-512) | El `victory.exe` de la v1.0.7 a la v1.0.12 está compilado para Zen 5 y usa AVX-512. En otro CPU, usa la v1.0.4 (genérica). |
| GPU | NVIDIA RTX 5070 12 GB | Necesita Shader Model 6.6 y mesh shaders. |
| RAM | **16 GB** | Objetivo del proyecto. Foxhound recomienda 32 GB; el launcher compensa con archivo físico y tiles. |
| Page file | **Gestionado por Windows** (sin tamaño fijo) | Windows lo amplía solo si el juego lo pide; no se reservan 40 GB. La reserva de 4 GB + tiles es un fallback. |
| Almacenamiento | Juego + 20 GB libres | Caché de shaders (~10 GB según Foxhound) y archivo de páginas físicas (6,1 GiB reservados enteros), más margen para preparar. En una **BX500 SATA sin DRAM**, el page file gestionado evita reservar y paginar decenas de GB contra la unidad. El launcher avisa antes de preparar si la unidad de la caché no llega a 20 GiB y ofrece elegir otra. |
| Sistema | Windows 11 x64 | Windows 10 22H2 también, con el D3D12 incluido. |

El diseño no exige ampliar a 32 GB, pero conviene saber lo que pasa: Foxhound retiene entre
22 y 27 GB y una partida puede llegar a ~48 GB sin los ahorros nuevos. Con 16 GB de RAM el
page file aporta el resto, así que el juego no se cierra, pero **puede paginar y dar tirones**.
Lo que no se puede negociar es que ese page file esté en un **SSD**.

El modo por defecto deja el page file **gestionado por Windows**: sin tamaño fijo, Windows lo
amplía solo si hace falta. Sobre eso, el launcher activa `VICTORY_FILE_PHYSICAL=1` (las páginas
físicas del título van a un archivo temporal del SSD) y `VICTORY_WINDOWS_TILED=1` (ventanas con
tiles solo para las páginas usadas, activadas solas con 20 GB de RAM o menos). El laboratorio
`tools/MemoryLab` mide que 4 GiB de archivo añaden ~0 de commit frente a ~4,1 GB de pagefile, y
que un rango de 4 GiB con 256 MiB usados aporta ~15 MB de commit. La memoria privada de
Foxhound (allocators, uploads) sigue contando; si el juego se cerrara con `Failed to allocate`,
**Equipo** ofrece un page file fijo de 4 GB + tiles como reserva. Nunca pide 40 GB.

## Software

- **Foxhound 0.8.3.5**, incluido en el ejecutable.
- **NVIDIA Streamline 2.14.16**, incluido. Habilita DLSS, pero los presets nativos no lo usan.
- **Perfil 0.8.3** (`profile.toml` + `bcpack-tables.bin`), incluido y validado para la build
  1.0.2.1.
- **D3D12Core.dll**, incluido para Windows 10. En Windows 11 se usa el runtime del sistema.
- **Visual C++ 2015-2022 x64**, si Windows no lo trae o es más viejo: `victory.exe` importa
  `VCRUNTIME140.dll` y `VCRUNTIME140_1.dll`, y el ejecutable del juego más varias DLL del
  título importan `MSVCP140.dll`. El launcher las copia de la carpeta del juego; si no están
  allí, pide el redistribuible oficial.
- **Driver NVIDIA 570 o superior** para RTX 50.

## Juego

- Build Xbox Series **1.0.2.1**: `game_scarlett_master.exe`, `MicrosoftGame.Config` y los
  `.rpf` en la misma carpeta.
- TitleId `7952987A`, `TargetDeviceFamily="Scarlett"`.
- Hash BLAKE3 esperado del ejecutable del juego:

  ```text
  b99f876b74d4a77f03af5f878223b27bd647b5c35a79d5decd9f716504239e93
  ```

  Si el perfil no coincide con la build, Foxhound puede arrancar igual, pero los parches de
  resolución, DLSS y frame rate no se aplican. Desde la v1.0.9 el launcher ejecuta
  `victory.exe title-profile status "<exe>"` antes de preparar, comprueba los grupos que
  necesita el preset y, si falta alguno, ofrece Series S 1080p como reserva. También avisa
  si la build del `.exe` no es la del perfil (`exe=differs`).

## Memoria: la cuenta que importa

| RAM | Page file | Total comprometible | Resultado |
|---|---|---|---|
| 16 GB | Gestionado por Windows | Variable (63 GB en la prueba) | **Modo por defecto**: Windows amplía el archivo solo si el juego lo pide. |
| 16 GB | 4 GB fijo en SSD | 20 GB | **Reserva**: archivo + tiles; solo si el modo gestionado falla. |
| 16 GB | 32 GB fijo | 48 GB | También sirve, pero reserva más de lo necesario. |
| 32 GB | Gestionado por Windows | Variable | Menos paginación; no es el objetivo. |

El launcher detecta el page file actual. En el caso normal ya está gestionado por Windows y no
hay que tocar nada. Solo si está **desactivado o es demasiado pequeño**, ofrece dejarlo
gestionado y pide permisos de administrador; el cambio requiere reiniciar Windows. Si el page
file actual está en un HDD, la página **Equipo** avisa.

## Presets

| Preset | Resolución | DLSS / FSR | Frame generation | Límite | Memoria |
|---|---|---|---|---|---|
| Series X · 30 nativo | 1440p | No | No | 30 fps | Ahorrar |
| Series X · 60+ nativo | 1440p | No | No | Sin límite | Ahorrar |
| Series S · 30 seguro | 1080p | No | No | 30 fps | Ahorrar |

El preset de Series X a 30 es el que busca la paridad visual con consola. El de 60+ mantiene el
mismo perfil y quita el límite; es el intento de rendimiento, no una garantía. El de Series S
baja a 1080p y es el que tiene más margen con 16 GB.

### HUD y perfil 0.8.3.5

El perfil incluido es el 0.8.3: el mundo se renderiza a 1440p, pero el HUD y los menús se dibujan
a 1440p en vez del lienzo 4K de consola, así que se ven algo más grandes. El perfil 0.8.3.5
mantiene el HUD a tamaño consola y añade `pipelines.bin` para compilar pipelines antes del primer
arranque. Se distribuye aparte en el Discord de Foxhound (<https://discord.gg/MTtk4eYgBS>).

Si lo consigues, copia `profile.toml`, `bcpack-tables.bin` y `pipelines.bin` en
`%LOCALAPPDATA%\Flamingo64\Foxhound` o cárgalo desde **Perfil → Elegir otros archivos**. El
launcher no sobrescribe los archivos existentes. Sin ese perfil, la paridad es 1:1 en el mundo,
no en el HUD.

### Rendimiento medido por Foxhound

Foxhound 0.8.3.5 documenta unos **26 ms por frame** de coste de su capa en gameplay, lo que
deja un techo de unos 38 fps antes de contar la GPU. En su equipo de pruebas (RTX de 12 GB y
32 GB de RAM), el perfil Series X a 1440p con DLSS Balanced dio unos **20 fps de mediana** y
no mantuvo 30 en escenas exteriores cargadas. Con 16 GB de RAM avisa de paginación y tirones
incluso en Series S.

El 9800X3D y la RTX 5070 pueden mejorar esas cifras, pero el límite del runtime sigue ahí. Por
eso el launcher incluye un **contador de FPS** en **Ajustes → Diagnóstico en pantalla**: activa
el contador, juega una zona con tráfico y compara. Si el preset de 1440p baja de 30 de forma
sostenida, usa el de 1080p.

## Lo que no incluye

- El juego ni archivos del juego.
- Una garantía de 30 fps estables en todas las escenas con 16 GB.
- Una garantía de 60 fps con este runtime.
- Soporte para GPU sin Shader Model 6.6.

## Comprobaciones que hace el launcher

1. Windows, CPU, GPU, VRAM, driver, RAM y espacio libre.
2. `game_scarlett_master.exe`, `MicrosoftGame.Config`, número de `.rpf` y tamaño.
3. Foxhound, `victory.exe`, Streamline, perfil y tablas.
4. Page file y memoria comprometible: RAM + lo que puede crecer el page file, menos 8 GB de
   reserva de disco y los 20 GB de caché cuando comparten volumen.
5. Escritura de `launcher.ini` con el preset elegido y sonda real de escritura del archivo
   físico (si falla, se desactiva también para `--prepare`).
6. Perfil contra el ejecutable real y grupos necesarios para el preset.
7. Preparación de shaders y pipelines antes del primer arranque.
