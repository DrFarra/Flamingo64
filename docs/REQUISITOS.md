# Requisitos

Flamingo64 es un launcher para GTA VI build Xbox Series 1.0.2.1 sobre Foxhound. Esta página
resume lo que necesita el equipo para que el launcher pueda dejar el juego listo.

## Hardware objetivo

| Componente | Valor | Nota |
|---|---|---|
| CPU | Ryzen 7 9800X3D (x64 con AVX2) | Sin AVX2, `victory.exe` no arranca. |
| GPU | NVIDIA RTX 5070 12 GB | Necesita Shader Model 6.6 y mesh shaders. |
| RAM | **16 GB** | El launcher está ajustado a 16 GB, no a 32. |
| Page file | **40 GB en SSD** | RAM + page file = 56 GB comprometibles. |
| Almacenamiento | Juego + 45 GB libres | Caché de shaders, pipelines y page file. |
| Sistema | Windows 11 x64 | Windows 10 22H2 también, con el D3D12 incluido. |

No hace falta ampliar a 32 GB. El juego compromete unos 48 GB; con 16 GB de RAM el page file
aporta el resto. Lo que no se puede negociar es que ese page file esté en un **SSD** y tenga
40 GB fijos.

## Software

- **Foxhound 0.8.3.5**, incluido en el ejecutable.
- **NVIDIA Streamline 2.14.16**, incluido. Habilita DLSS, pero los presets nativos no lo usan.
- **Perfil 0.8.3** (`profile.toml` + `bcpack-tables.bin`), incluido y validado para la build
  1.0.2.1.
- **D3D12Core.dll**, incluido para Windows 10. En Windows 11 se usa el runtime del sistema.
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
  resolución, DLSS y frame rate no se aplican. El launcher avisa en **Perfil**.

## Memoria: la cuenta que importa

| RAM | Page file | Total comprometible | Resultado |
|---|---|---|---|
| 16 GB | 40 GB fijo en SSD | 56 GB | Configuración objetivo. |
| 16 GB | 32 GB | 48 GB | Justo; puede fallar en escenas pesadas. |
| 16 GB | Gestionado por Windows | Variable | Normalmente insuficiente. |
| 32 GB | 20 GB | 52 GB | También sirve, pero no es el objetivo. |

El launcher detecta el page file actual. Si no llega, ofrece configurar 40 GB en la unidad
con más espacio libre y pide permisos de administrador. El cambio requiere reiniciar Windows.

## Presets

| Preset | Resolución | DLSS / FSR | Frame generation | Límite | Memoria |
|---|---|---|---|---|---|
| Series S · 30 nativo | 1080p | No | No | 30 fps | Ahorrar |
| Series X · 60+ nativo | 1440p | No | No | Sin límite | Ahorrar |

El preset de 30 fps es el suelo seguro y no usa ningún upscaler. El de 60+ es el objetivo de
rendimiento; si los 16 GB provocan tirones, se puede bajar a 1080p o volver al de 30.

## Lo que no incluye

- El juego ni archivos del juego.
- Una garantía de 60 fps en todas las escenas.
- Soporte para GPU sin Shader Model 6.6.

## Comprobaciones que hace el launcher

1. Windows, CPU, GPU, VRAM, driver, RAM y espacio libre.
2. `game_scarlett_master.exe`, `MicrosoftGame.Config`, número de `.rpf` y tamaño.
3. Foxhound, `victory.exe`, Streamline, perfil y tablas.
4. Page file y memoria comprometible.
5. Escritura de `launcher.ini` con el preset elegido.
6. Preparación de shaders y pipelines antes del primer arranque.
