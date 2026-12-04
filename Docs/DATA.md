# Data Corruption

GHOST intenta impedir la recuperación de un archivo virtual durante 60 segundos. AEGIS gana una estrella si reconstruye exactamente sus bytes antes del límite. Si se agota el tiempo, gana GHOST.

## Controles

- **AEGIS** compara el tramo y la clave corta de cada fragmento con el manifiesto. La pista sigue siendo útil aunque un señuelo tenga el mismo número de tramo. Arrastra un bloque a una ranura o selecciónalo y pulsa la ranura. Puedes mover o intercambiar bloques colocados, y devolverlos a la bandeja con **Retirar**. **Restaurar** recupera desde la copia virtual un bloque dañado y le da un escudo temporal. **Proteger** permite activar ese escudo manualmente una vez por bloque encajado.
- **GHOST** selecciona un bloque original en la bandeja o en el contenedor. **Corromper** (28 E) altera un byte y expulsa el bloque de la ranura, **Señuelo** (19 E) agrega una copia modificada del mismo tramo y **Desordenar** (24 E) cambia su posición y lo descoloca si estaba encajado. La energía se regenera. Cada ataque tiene un intervalo mínimo y cada tipo de alteración solo puede aplicarse una vez por bloque. Los bloques protegidos resisten las alteraciones.
- **Verificación**. Con todas las ranuras llenas, AEGIS pulsa **Comprobar SHA-256**. Una comprobación incorrecta acorta el plazo. El mismo ensamblaje no puede penalizarse de nuevo sin cambios.

| Dificultad | Ranuras | Señuelos iniciales | Restauración | Escudo | Penalización |
| --- | ---: | ---: | ---: | ---: | ---: |
| Principiante | 5 | 1 | 1,6 s | 6,5 s | 4 s |
| Experta | 7 | 2 | 2,3 s | 4,5 s | 6 s |

En Experta el tablero empieza con un bloque dañado y GHOST recarga más rápido. La duración y las penalizaciones se pueden ajustar en `DataRules`.

## SHA-256 y alcance

El Host de Unity genera los bytes originales en memoria y calcula su SHA-256 con `System.Security.Cryptography.SHA256`. Al recibir una solicitud, concatena los fragmentos en el orden de las ranuras, calcula el hash real y compara ambas huellas. Las pantallas muestran el hash original y el del último intento. La clave corta es una pista didáctica para armar el archivo, no la comprobación criptográfica. El flujo opera sobre datos virtuales y no modifica archivos del equipo. Una etapa futura integrará esta operación con FastAPI.

## Cómo probar

En Unity 6000.6.4f1, abre `Assets/Scenes/ProtocoloCero.unity`, pulsa **Play**, entra como visitante y elige **Trabajo → Data Corruption**. Inicia el entrenamiento con cualquiera de las dos facciones. **Estoy listo** adelanta la cuenta y **Ayuda** reabre las instrucciones durante la ronda.

En LAN, el Host elige la operación y crea la partida. El segundo jugador entra con la facción opuesta y se conecta a la IPv4 del Host, normalmente por **UDP 7777**. Ambos extremos deben usar la misma versión de desarrollo y marcarse preparados. Consulta la [guía LAN](NETWORK.md).

La validación LAN usó dos extremos por loopback en un mismo equipo. Falta verificar la partida entre dos computadoras físicas.
