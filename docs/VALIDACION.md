# Validación en el PC objetivo

> Esta es la prueba que falta. En el PC de desarrollo no hay una GPU con Shader Model 6.6,
> así que el juego no puede arrancar. Todo lo que sigue se ejecuta en el PC con la RTX 5070.
>
> **El SSD del PC objetivo es una Crucial BX500 (SATA, sin DRAM).** La Fase A (40 GB)
> sirve para el primer arranque y para comprobar que el juego carga, pero no es el modo
> de uso: paginar decenas de GB contra esa unidad produce tirones. Para jugar, usa la
> Fase B (4 GB + archivo físico + tiles). La v1.0.5 preasigna el archivo, desactiva su
> compresión y agrupa las lecturas; si el working set supera la RAM, seguirá habiendo E/S.

## Qué queremos demostrar

1. Que el juego carga y se mantiene estable con **16 GB de RAM + 40 GB de page file**.
2. Que el modo **16 GB + 4 GB** (páginas físicas en archivo + ventanas por tiles) también
   carga y no aparece `Failed to allocate`.
3. Cuántos fps reales dan los presets **Series X · 30** y **Series X · 60+** en tres zonas:
   ciudad, autopista y campo con lluvia.
4. Si el HUD y los menús quedan al tamaño de consola a 1440p (hace falta el perfil 0.8.3.5).

## Antes de empezar

- Launcher **v1.0.5** o posterior (build Zen 5, preasignación y prefetch del archivo físico).
- Driver NVIDIA **570 o superior**.
- Juego build **1.0.2.1** completo, en SSD.
- Perfil **0.8.3.5** si lo tienes: **Perfil → Añadir** y elige `profile.toml` junto a
  `bcpack-tables.bin` y `pipelines.bin`. Sin ese perfil, el HUD a 1440p puede salir grande.
- Cierra navegador, Discord y overlays. El layer avisa de paginación con poca RAM libre.

## Fase A · modo seguro (40 GB)

> En la BX500, esta fase es solo para el primer arranque: valida que el juego carga y
> que el perfil coincide. No la uses para sesiones largas; para jugar, pasa a la Fase B.

1. **Equipo → Configurar 40 GB**. Acepta el permiso de administrador y reinicia.
2. **Juego → Preparar shaders**. Tarda 10–40 minutos; no cierres la ventana. Anota si termina
   bien y cuánto tarda.
3. **Ajustes**: Series X · 30 nativo, 1440p, DLSS off, 30 fps, memoria «Ahorrar (16 GB)»,
   ventanas normales, mapa de memoria **on**.
4. Juega 10 minutos por zona:
   - centro de la ciudad con tráfico;
   - autopista a velocidad máxima;
   - campo con lluvia o vegetación densa.
5. Anota por zona: fps medio, fps mínimo, tirones y cualquier artefacto visual.
6. **Registro → Guardar informe**. Se crea un ZIP en el escritorio.

## Fase B · modo 16 GB + 4 GB

1. **Equipo → Configurar 4 GB (experimental)**. Acepta y reinicia. El launcher activa las
   ventanas por tiles automáticamente.
2. Repite la misma ruta de 10 minutos por zona.
3. Busca en el registro `Failed to allocate`, cierres, texturas que no cargan o menús rotos.
4. **Registro → Guardar informe**.
5. En el log de Foxhound busca las líneas `memory map (...)` (una por minuto). Anota el
   **pico de committed** y las categorías que más crecen.

## Fase C · 60 fps

1. **Ajustes → Series X · 60+ nativo** (sin límite de fps, DLSS off, 1440p).
2. Mide las mismas tres zonas. Si baja de 30, vuelve al preset de 30.
3. Guarda el informe.

## Cómo decidir

| Resultado | Decisión |
|---|---|
| Fase A estable a 30 fps | En un NVMe, usa 40 GB como modo principal. |
| Fase A con tirones en la BX500 | Normal: el pagefile de 40 GB castiga el disco. Para jugar, pasa a Fase B. |
| Fase B estable y pico < ~19 GB | Puedes quedarte en 16 + 4; guarda el informe. |
| Fase B falla con `Failed to allocate` | Vuelve a 40 GB (en la BX500, con tirones). El modo 4 GB necesita más ahorro o el perfil 0.8.3.5. |
| Fase C supera 30 estables | Usa 60+ en escenas ligeras; no fuerces 60 en ciudad. |
| HUD grande a 1440p | Falta el perfil 0.8.3.5; instálalo en Perfil. |

## Qué enviar de vuelta

- El ZIP de **Guardar informe** de cada fase.
- Por zona: fps medio, fps mínimo y si hubo tirones.
- Si apareció `Failed to allocate`, texturas rotas o cierres.
- Si el perfil instalado es el 0.8.3 o el 0.8.3.5.

Con eso se decide si el modo 4 GB se queda, si hay que volver a 40 GB y qué preset es el
suelo real en la RTX 5070.
