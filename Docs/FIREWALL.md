# Firewall Siege

Firewall Siege simula el tráfico hacia un servidor en tres rutas. Cada ronda dura 45 segundos y parte de 100 puntos de integridad y 100 unidades de energía. GHOST gana si la integridad llega a cero antes del límite. AEGIS gana si el servidor sigue operativo al llegar al límite. El árbitro concede una estrella y fija el resultado una sola vez.

## Controles

- **GHOST** selecciona un paquete y una ruta y pulsa **Enviar paquete**. El catálogo muestra el coste, el daño y la duración del envío. La energía se regenera y hay una pausa mínima entre envíos. Cada ruta admite dos paquetes simultáneos. Los señuelos y el tráfico legítimo no infligen daño directo.
- **AEGIS** selecciona un paquete para ver su señal, ruta y tiempo restante. Puede arrastrarlo a **Permitir**, **Inspeccionar** o **Bloquear**, o pulsar esos botones con el paquete seleccionado. Inspeccionar revela el sello tras una espera, mientras el paquete continúa en tránsito. Permitir lo entrega de inmediato. Bloquear lo retira, pero si era legítimo se registra un falso positivo y se pierde integridad.
- Un paquete malicioso permitido o que alcance el servidor inflige daño. El registro muestra envíos, recepciones y bloqueos. Al finalizar, ambos roles ven la facción ganadora y las métricas de la misma ronda.

| Paquete | Energía | Daño al llegar |
| --- | ---: | ---: |
| Amenaza básica | 21 | 10 |
| Corrupción | 30 | 17 |
| Señuelo | 10 | 0 |
| Legítimo | 8 | 0 |
| Alta intensidad, solo Experta | 43 | 27 |

**Principiante** ofrece señales más claras y más tiempo de tránsito. La energía se regenera a 10 unidades por segundo y un falso positivo cuesta 5 puntos. **Experta** reduce el tránsito en 1,4 segundos, usa señales ambiguas, agrega Alta intensidad, reduce la recarga a 8 y aumenta la penalización a 8 puntos.

## Cómo probar

Abre `Assets/Scenes/ProtocoloCero.unity` con Unity 6000.6.4f1. Entra como visitante, elige una facción y selecciona **Trabajo → Firewall Siege**, la dificultad y **Iniciar entrenamiento**. Repite con la otra facción para probar ambos papeles. La IA usa las mismas reglas y, al defender, espera para reaccionar, utiliza las pistas visibles y puede equivocarse. **Ayuda** reabre la guía durante el entrenamiento y el reloj continúa.

Para jugar por LAN, el Host selecciona **Firewall Siege** y **Crear partida**. El otro jugador elige la facción opuesta y se conecta a su IPv4 y puerto, normalmente **UDP 7777**. Comprueben la operación en ambos escritorios y pulsen **Estoy preparado**. Ambos pueden adelantar las instrucciones con **Estoy listo**. La cuenta de tres segundos precede al inicio. Consulta la [guía LAN](NETWORK.md#verificación-para-la-exposición).

Las pruebas dirigidas se encuentran en `FirewallRefereeTests`, `FirewallLanTests` y `FirewallStationTests`. La revisión cubrió ambas facciones a 1920×1080 y 1366×768, una regresión de Malware Delivery y un duelo de Firewall Siege con dos procesos de Windows en el mismo equipo. Queda por comprobar una partida entre dos computadoras físicas. Cada duelo es una ronda independiente y usa copias de la misma versión de desarrollo en los dos extremos.
