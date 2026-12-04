# Validación en el PC objetivo

> Esta es la prueba que falta. En el PC de desarrollo no hay una GPU con Shader Model 6.6,
> así que el juego no puede arrancar. Todo lo que sigue se ejecuta en el PC con la RTX 5070.
>
> **La v1.0.7 ya no exige un page file de 40 GB.** El modo por defecto deja el page file
> gestionado por Windows: sin tamaño fijo, Windows lo amplía solo si el juego lo pide. La
> Fase A de 40 GB ya no existe. La reserva de 4 GB + tiles queda solo para el caso de que
> el juego se cierre con `Failed to allocate`.
>
> **El SSD del PC objetivo es una Crucial BX500 (SATA, sin DRAM).** Paginar decenas de GB
> contra esa unidad produce tirones. Por eso el page file gestionado (que crece solo lo
> necesario) y los ahorros de archivo físico + tiles son el modo de uso; no se reservan
> 40 GB por adelantado.

## Qué queremos demostrar

1. Que el juego carga y se mantiene estable con **16 GB de RAM + page file gestionado por
   Windows**, sin tocar el page file y sin 40 GB fijos.
2. Que la preparación de shaders (`--prepare`) termina sin el aviso de 52 GB de Foxhound.
3. Que la reserva **4 GB + páginas físicas en archivo + tiles** también carga si el modo
   gestionado fallara, sin volver a 40 GB.
4. Cuántos fps reales dan los presets **Series X · 30** y **Series X · 60+** en tres zonas:
   ciudad, autopista y campo con lluvia.
5. Si el HUD y los menús quedan al tamaño de consola a 1440p (hace falta el perfil 0.8.3.5).
6. Que el launcher detecta el perfil correcto antes de preparar: grupos `native_output`,
   `scene_scale`, `upscaler_path` y `frame_rate`, sin `exe=differs`, y que ofrece Series S
   1080p si falta alguno.

## Antes de empezar

- Launcher **v1.0.12** o posterior.
- Driver NVIDIA **570 o superior**.
- Juego build **1.0.2.1** completo, en SSD.
- Perfil **0.8.3.5** si lo tienes: **Perfil → Elegir otros archivos** y elige `profile.toml`
  junto a `bcpack-tables.bin` y `pipelines.bin`. Sin ese perfil, el HUD a 1440p puede salir grande.
- Cierra navegador, Discord y overlays. El layer avisa de paginación con poca RAM libre.
- **No cambies el page file**: en Windows 11 lo normal es que ya esté gestionado
  automáticamente. El launcher lo detecta y no pide nada.

## Fase 0 — comprobaciones del launcher (5 minutos)

1. Copia el `.exe` a una carpeta limpia y ejecútalo. La primera vez debe extraer 31 archivos
   de payload (30 componentes + `.payload`) sin errores; además crea `settings.ini` y el
   registro. Si ya tenías una instalación, puede conservar tu `profile.toml` y tus tablas.
2. Abre una segunda instancia: debe enfocar la primera y cerrarse con «Flamingo64 ya está
   abierto», sin extraer ni escribir ajustes dos veces.
3. Pulsa **Preparar y jugar**. Antes de la preparación debe comprobar el perfil; si todo está
   bien, no muestra ningún aviso y el registro contiene una línea `PROFILE loaded ...` con
   `tables=ok`, `bcpack=ok` y sin `exe=differs`. En un Windows recién instalado, comprueba
   que `%LOCALAPPDATA%\Flamingo64\Foxhound` tiene `vcruntime140.dll`,
   `vcruntime140_1.dll` y `msvcp140.dll`, o que ya existen en `C:\Windows\System32`; el
   registro muestra `Runtime VC++: copiado ...` si el launcher tuvo que traerlas del juego.
4. Si el perfil no trae los grupos del preset, debe ofrecer **Series S 1080p**. Prueba las
   tres respuestas (Sí, No, Cancelar) al menos una vez.
5. Mira **Equipo → Memoria**: el launcher descuenta 8 GB de reserva de disco y 20 GB de caché
   cuando el page file y la caché comparten unidad. Anota el valor que muestra.
6. Cierra el launcher mientras el juego está abierto: debe ofrecer minimizarse y seguir
   jugando. No debe dejar el juego con la salida redirigida a un proceso muerto. Con el
   juego abierto, **Preparar y jugar** y **Preparar shaders** deben quedar deshabilitados.

## Fase 1 — page file gestionado por Windows (modo por defecto)

1. Abre el launcher y mira **Equipo → Page file**. Debe decir **«Windows gestiona · hasta
   X GB»** y la memoria debe salir en verde. Si dice «Sin page file» o el aviso está en
   ámbar, pulsa **Usar page file de Windows**, acepta el permiso de administrador y reinicia.
   En el caso normal no hay que pulsar nada ni reiniciar.
2. **Inicio → Preparar shaders**. Tarda 10–40 minutos; no cierres la ventana. Anota si termina
   bien y cuánto tarda. Ya no debe aparecer ninguna ventana de Foxhound pidiendo 52 GB. Si
   el perfil no puede aplicarse, anota el aviso exacto y si elegiste Series S 1080p.
3. **Ajustes**: Series X · 30 nativo, 1440p, DLSS off, 30 fps, memoria «Ahorrar (16 GB)»,
   ventanas por tiles activadas (se activan solas con 16 GB), mapa de memoria **off**
   (es un diagnóstico opt-in; solo se activa para medir).
4. Juega 10 minutos por zona:
   - centro de la ciudad con tráfico;
   - autopista a velocidad máxima;
   - campo con lluvia o vegetación densa.
5. Anota por zona: fps medio, fps mínimo, tirones y cualquier artefacto visual.
6. **Registro → Guardar informe**. Se crea un ZIP en el escritorio.
7. En el log del juego (`%LOCALAPPDATA%\Flamingo64\logs\victory-*.log`) busca `Failed to
   allocate`, `PROFILE loaded` e `imports bound ... missing=0`. Adjunta el ZIP.

## Fase 2 — reserva 4 GB + tiles (solo si la Fase 1 falla)

> Úsala solo si la Fase 1 se cierra con `Failed to allocate` o el launcher marca la memoria
> en ámbar. No es el modo recomendado en la BX500: un page file fijo de 4 GB más tiles
> reduce el commit, pero la memoria privada del layer sigue contando.

1. **Equipo → Page file de 4 GB (experimental)**. Acepta y reinicia. El launcher activa las
   ventanas por tiles automáticamente.
2. Repite la misma ruta de 10 minutos por zona.
3. Busca en el registro `Failed to allocate`, cierres, texturas que no cargan o menús rotos.
4. **Registro → Guardar informe**.
5. Activa **Ajustes → Mapa de memoria: on (diagnóstico)** y busca en el log las líneas
   `memory map (...)` (una por minuto). Anota el pico de committed y las categorías que más
   crecen; al terminar, vuelve a dejarlo en off.
6. Si falla, vuelve a **Equipo → Usar page file de Windows** y reinicia. No hay que volver
   a 40 GB.

## Fase 3 — 60 fps

1. **Ajustes → Series X · 60+ nativo** (sin límite de fps, DLSS off, 1440p).
2. Mide las mismas tres zonas. Si baja de 30, vuelve al preset de 30.
3. Guarda el informe.

## Cómo decidir

| Resultado | Decisión |
|---|---|
| Fase 1 estable a 30 fps | Quédate en el page file gestionado. No hace falta 40 GB. |
| Fase 1 con tirones en la BX500 | Normal si Windows amplía el archivo: prueba Series S 1080p y cierra apps de fondo. |
| Fase 1 falla con `Failed to allocate` o error 1455 | Pasa a la Fase 2 (4 GB + tiles). Si sigue, adjunta el informe. |
| Fase 2 estable y pico < ~19 GB | Puedes quedarte en 4 GB + tiles; guarda el informe. |
| Fase 2 también falla | Vuelve al page file gestionado y envía el informe; el problema no es el tamaño del page file. |
| Fase 3 supera 30 estables | Usa 60+ en escenas ligeras; no fuerces 60 en ciudad. |
| HUD grande a 1440p | Falta el perfil 0.8.3.5; instálalo en Perfil. |

## Qué enviar de vuelta

- El ZIP de **Guardar informe** de cada fase.
- Por zona: fps medio, fps mínimo y si hubo tirones.
- Si apareció `Failed to allocate`, texturas rotas o cierres.
- Si el perfil instalado es el 0.8.3 o el 0.8.3.5.
- El valor de **Equipo → Page file** (gestionado, 4 GB o sin page file) antes de cada fase.

Con eso se decide si el modo gestionado se queda como principal, si la reserva de 4 GB
mejora algo en la BX500 y qué preset es el suelo real en la RTX 5070.
