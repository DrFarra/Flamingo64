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
| Almacenamiento | SSD con el juego + 45 GB libres |
| Page file | 40 GB en SSD (lo configura el launcher) |

El launcher está pensado para **16 GB**, no para 32. La clave es el page file: el juego
compromete unos 48 GB y Windows necesita poder darlos. Con 16 GB de RAM y 40 GB de page
file hay 56 GB comprometibles, suficientes para el preset seguro.

## Descarga y uso

1. Entra en [Releases](https://github.com/DrFarra/Flamingo64/releases/latest) y descarga
   `Flamingo64.exe`.
2. Ejecútalo. Al no estar firmado, Windows puede mostrar SmartScreen:
   **Más información → Ejecutar de todas formas**.
3. Pulsa **Examinar** y elige la carpeta que contiene `game_scarlett_master.exe` y los `.rpf`.
4. Pulsa **Preparar y jugar**.
   - La primera vez extrae los componentes en `%LOCALAPPDATA%\Flamingo64`.
   - Si el page file no llega a 40 GB, pide permisos de administrador, lo configura y ofrece
     reiniciar. Acepta el reinicio.
   - Tras reiniciar, vuelve a abrir el launcher y pulsa **Preparar y jugar**. La primera
     preparación de shaders puede tardar entre 10 y 40 minutos.
   - Cuando termina, el juego arranca con el preset elegido.
5. Los siguientes arranques son rápidos: abre el launcher y pulsa **Preparar y jugar**.

## Presets nativos (sin DLSS ni frame generation)

Los dos presets por defecto son **nativos**. No usan DLSS, FSR ni frame generation.

| Preset | Resolución | Upscaling | Límite | Memoria |
|---|---|---|---|---|
| **Series S · 30 nativo** | 1080p | Ninguno | 30 fps | Ahorrar memoria |
| **Series X · 60+ nativo** | 1440p | Ninguno | Sin límite | Ahorrar memoria |

- **Series S · 30 nativo** es el suelo seguro: 30 fps nativos a 1080p, sin trucos.
- **Series X · 60+ nativo** es el objetivo de rendimiento: 1440p nativo y sin límite. Si la
  ciudad provoca tirones por los 16 GB de RAM, baja a 1080p o vuelve al preset de 30.
- En **Ajustes** puedes cambiar resolución, límite de FPS, texturas y memoria. Las opciones
  de DLSS siguen disponibles, pero **no forman parte de los presets nativos**.

El preset de 30 fps es el suelo seguro que busca el diseño. Superar los 60 fps depende del
build, del driver y de la escena; el launcher deja el equipo en las mejores condiciones para
intentarlo, pero no puede prometer una cifra que solo se mide jugando.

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
- **Memoria:** 16 GB de RAM + page file fijo de 40 GB en SSD.
- **Espacio:** el juego más unos 20 GB para caché y page file.
- **Windows 10:** el launcher incluye `D3D12Core.dll`; en Windows 11 se usa el runtime del
  sistema.

## Primer arranque

1. El launcher comprueba Windows, CPU, GPU, RAM, page file y espacio.
2. Extrae Foxhound, Streamline, el perfil y las tablas.
3. Escribe `launcher.ini` con el preset nativo.
4. Si hace falta, configura el page file y pide reiniciar.
5. Ejecuta `--prepare` para traducir shaders y compilar pipelines.
6. Lanza el juego con `--play`.

La traducción de shaders es la parte lenta: unos **26.700 shaders** la primera vez. No es un
cierre ni un congelamiento; el launcher muestra el progreso y el registro.

## Problemas frecuentes

| Síntoma | Causa probable | Solución |
|---|---|---|
| “GPU no compatible” | GPU sin Shader Model 6.6 | Usa la RTX 5070; no arranques con la integrada. |
| “Memoria justa” | Page file pequeño | Pulsa **Configurar 40 GB** y reinicia. |
| Se cierra al cargar la ciudad | RAM + page file insuficientes | Page file fijo de 40 GB en SSD. |
| Primer arranque muy lento | Shaders sin traducir | Espera; solo pasa la primera vez. |
| DLSS no aparece | Streamline no instalado | Reinstala componentes; el preset nativo no lo necesita. |
| El juego no arranca | Falta la carpeta o la build no es 1.0.2.1 | Revisa **Juego** y **Registro**. |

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
