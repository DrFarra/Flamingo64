# Memoria: pagefile, archivo y tiles

> Medido el 2026-12-03 en el PC de desarrollo (16 GB de RAM, pagefile de 17 GB,
> Windows 11, SSD). No requiere GPU ni el juego.

## Qué queríamos saber

Foxhound documenta 22–27 GB comprometidos en gameplay y recomienda 40 GB de
pagefile para 16 GB de RAM. El objetivo del proyecto es 16 GB + 4 GB. La pregunta
concreta: **¿qué parte de esa memoria se puede sacar del commit de Windows?**

Windows distingue tres formas de memoria:

1. **Privada comprometida** (`VirtualAlloc(MEM_COMMIT)`, heap, allocators):
   cuenta entera en el commit, se toque o no.
2. **Sección respaldada por pagefile** (`CreateFileMapping(INVALID_HANDLE_VALUE)`):
   cuenta en el commit según se comprometen las páginas.
3. **Sección respaldada por archivo** (`CreateFileMapping(hFile)`): las páginas
   van al archivo; no deberían contar en el commit.

`VICTORY_FILE_PHYSICAL=1` cambia las páginas físicas del título de (2) a (3).
`VICTORY_WINDOWS_TILED=1` representa una ventana grande con tiles de 64 KiB solo
para las páginas usadas, en vez de una sección entera.

## Método

Herramienta: `tools/MemoryLab/MemoryLab.cs`, compilada con `csc.exe` x64.

Cada prueba corre en un proceso hijo distinto y mide, antes y después:

- commit del sistema: `GlobalMemoryStatusEx` → `ullTotalPageFile - ullAvailPageFile`;
- memoria privada y working set del proceso: `GetProcessMemoryInfo`.

Tamaño: 4 GiB por prueba. En las pruebas "sparse" se toca 1 página de cada 16
(256 MiB de 4 GiB). En "tiled" se reserva un rango de 4 GiB y se mapean 64 KiB
de archivo cada 1 MiB (256 MiB usados).

```powershell
# Compilar
csc.exe /nologo /target:exe /platform:x64 /optimize+ /debug- `
  /out:artifacts\memorylab\MemoryLab.exe tools\MemoryLab\MemoryLab.cs

# Ejecutar
.\artifacts\memorylab\MemoryLab.exe --full
```

## Resultados (4 GiB)

| Prueba | Pedido | Tocado | Commit añadido al tocar | Working set | Tiempo |
|---|---:|---:|---:|---:|---:|
| `private` | 4096 MB | 4096 MB | **+4084,6 MB** | 4110 MB | 1,6 s |
| `private-sparse` | 4096 MB | 256 MB | **+4101,6 MB** | 270 MB | 0,3 s |
| `pagefile` | 4096 MB | 4096 MB | **+4107,2 MB** | 4110 MB | 2,6 s |
| `file` | 4096 MB | 4096 MB | **−8,6 MB** | 4111 MB | 4,3 s |
| `file-sparse` | 4096 MB | 256 MB | **−1,6 MB** | 271 MB | 2,1 s |
| `file-tiled` | 4096 MB | 256 MB | **+15,4 MB** | 271 MB | 0,2 s |

El signo negativo de `file` es ruido de medición (el sistema liberó otra memoria
a la vez). Lo importante es que queda en ~0, no en ~4 GB.

CSV de la corrida: `artifacts/memorylab/results-20261203-173755.csv`.

## Lectura

- **Privada:** el commit se cobra por el rango completo, no por lo tocado.
  `private-sparse` compromete 4 GiB y solo usa 270 MB de RAM. No sirve para
  ahorrar commit; solo para ahorrar RAM física si no se toca.
- **Pagefile:** 4 GiB añaden ~4,1 GB de commit. Es el comportamiento que
  Foxhound describe y el que obliga al pagefile de 40 GB.
- **Archivo:** 4 GiB añaden ~0 de commit. La RAM física se usa al tocar, pero el
  sistema puede escribir las páginas al archivo y recuperarlas. Es el ahorro de
  4,7–6 GB que cita `VICTORY_FILE_PHYSICAL`.
- **Tiles:** un rango virtual de 4 GiB con 256 MiB usados añade ~15 MB de commit
  y 271 MB de working set. Es exactamente el mecanismo de `VICTORY_WINDOWS_TILED`.

## Lo que esto no demuestra

El laboratorio mide el sistema operativo, no el juego. Foxhound también tiene
memoria privada que no pasa por `VICTORY_FILE_PHYSICAL`:

- allocators y listas de comandos (la nota de Foxhound habla de ~9 GB);
- buffers de upload y copias write-combined (~4 GB);
- heaps y bibliotecas del propio proceso.

Esa memoria sigue contando en el commit. Por eso el modo 16 GB + 4 GB es
**experimental**: el ahorro de archivo y tiles puede dejar el pico cerca de
20 GB, pero no está garantizado hasta medirlo en la RTX 5070 con
`VICTORY_MEMORY_MAP=1`.

## Integración en el launcher

- `VICTORY_FILE_PHYSICAL=1` y `VICTORY_FILE_PHYSICAL_DIR=<cache>\physical` se
  activan siempre al preparar y al jugar.
- `VICTORY_RESIDENCY_LIMITED=1` se activa con 32 GB de RAM o menos.
- `VICTORY_WINDOWS_TILED=1` se activa solo con 20 GB de RAM o menos (y con el modo
  4 GB); se puede cambiar a mano en Ajustes.
- `VICTORY_MEMORY_MAP=1` es un interruptor de diagnóstico; escribe el desglose
  de las 7 categorías en el log una vez por minuto.
- El page file por defecto es el **gestionado por Windows**: sin tamaño fijo y sin
  reservar 40 GB; Windows lo amplía solo si el juego lo pide. El page file de 4 GB
  es una reserva explícita de la página Equipo; al aceptarla, el launcher activa
  las ventanas por tiles.

## SSD SATA sin DRAM: Crucial BX500

El PC objetivo usa una **Crucial BX500**, SATA y sin DRAM. Su límite no es el ancho de
banda secuencial (~540 MB/s) sino las operaciones pequeñas y dispersas: la unidad no
tiene caché DRAM que absorba los 4 KiB que genera la paginación de Windows. Con 16 GB
de RAM y un juego que compromete ~48 GB sin ahorros, reservar 40 GB de pagefile y
paginar decenas de GB contra la BX500 durante el gameplay produciría cuelgues y tirones.

Por eso la v1.0.7 **no reserva 40 GB**: deja el page file gestionado por Windows (que
crece solo si hace falta) y se apoya en el archivo físico y los tiles:

- `VICTORY_FILE_PHYSICAL=1` mueve las páginas del título a un archivo temporal que el
  port controla, en vez de dejarlas al pagefile del sistema.
- `VICTORY_WINDOWS_TILED=1` compromete solo las páginas usadas de las ventanas grandes.
- El page file gestionado cubre la memoria privada del runtime (allocators, uploads),
  que no pasa por el archivo ni por los tiles; Windows lo amplía solo si se necesita.

El modo de 4 GB + tiles queda como reserva si el juego se cerrara con
`Failed to allocate`; si eso pasa, el launcher puede volver al page file gestionado.
No hay que volver a 40 GB.

### Qué cambia la v1.0.5 en el archivo físico

El binario `victory.exe` incluye cuatro cambios pensados para discos lentos:

1. **Preasignación contigua** (`FileAllocationInfo`): el archivo se reserva entero antes
   de la primera escritura, para que NTFS lo coloque en un solo run y no lo fragmente a
   medida que el juego escribe páginas.
2. **Compresión NTFS desactivada** (`FSCTL_SET_COMPRESSION`): comprimir decenas de GB
   añadiría CPU y E/S aleatoria justo en el disco que se quiere aliviar.
3. **No indexado** (`FILE_ATTRIBUTE_NOT_CONTENT_INDEXED`): Windows Search no lee el
   archivo.
4. **Prefetch agrupado** (`PrefetchVirtualMemory`): al mapear un run de páginas del
   archivo se pide el rango de una vez (hasta 1 MiB), en lugar de dejar que el fault
   path lea 4 KiB por página.

Las cuatro son best-effort: si el volumen las rechaza, el archivo se usa como antes.
No convierten una BX500 en un NVMe. Si el working set activo supera la RAM, las páginas
tendrán que ir y volver del disco; lo que se reduce es el número de operaciones y se
evitan las peores (4 KiB dispersos, compresión y fragmentación).
