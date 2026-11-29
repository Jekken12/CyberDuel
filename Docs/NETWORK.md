# Transporte y autoridad

## Contratos

`LanRoom` conecta la carpeta Trabajo con un proveedor `ILanLobby`. Los controles consultan `Available`, `Active`, `BothPresent`, `Connected`, `LocalReady` y `PeerReady`. `Changed` indica que deben volver a leer los datos. `Started` entrega una operación a través de `Operation` cuando el servidor ha confirmado a ambos participantes.

`IOperationSession` es el límite entre la interfaz y los árbitros de Malware Delivery, Firewall Siege y Data Corruption. La vista manda un `OperationIntent` y lee un `OperationState`. El Host usa un reloj monotónico y el árbitro que corresponde a la operación anunciada en sala. En Firewall Siege y Data Corruption, AEGIS recibe pistas sin incluir la clase oculta del paquete o del fragmento. Los hashes y el resultado de Data Corruption provienen del árbitro del Host. El entrenamiento usa los mismos árbitros con una sesión local.

## Flujo de una sala

| Acción | Requisito y efecto |
|---|---|
| Crear | Host elige operación, dificultad, facción y puerto UDP de escucha. La sala reserva una plaza para la facción contraria. |
| Conectar por IP | Se utiliza la IPv4 y el puerto del anfitrión. Este camino sigue disponible en redes que filtran broadcast. |
| Preparado | El Host abre las instrucciones después de recibir ambas confirmaciones de la sala. |
| Instrucciones | El Host da 10 segundos en principiante o 5 en experta. Si ambas estaciones pulsan «Estoy listo», adelanta la cuenta de tres segundos. El reloj de juego arranca al terminar esa cuenta. |
| Jugar | El cliente envía intenciones. El Host usa su propio reloj y catálogo. A la llegada del paquete o vencimiento se resuelve el límite temporal antes de procesar las acciones recibidas en ese mismo milisegundo. |
| Perder conexión | La sala informa la pérdida de enlace. En una operación activa, el Host puede adjudicar abandono del cliente. Ante la pérdida del Host sin desenlace confirmado, el cliente abandona la sesión sin adjudicar una victoria. |

La LAN usa Netcode for GameObjects 2.13.3 sobre Unity Transport 6.6.0 y conexión directa por IPv4. Funciona sin servicios de Internet. El puerto predeterminado es **UDP 7777**. El protocolo de Data Corruption requiere la misma versión de desarrollo en ambos equipos. Los estados viajan como JSON UTF-8 con un límite de 5500 bytes por mensaje. El descubrimiento automático y las salas privadas de Internet quedan pendientes.

## Verificación para la exposición

1. Conecta ambos equipos al mismo Wi-Fi, hotspot o Ethernet y abre la misma versión del juego. En el equipo anfitrión, ejecuta `ipconfig` y toma la dirección IPv4 del adaptador conectado.
2. Desde **Trabajo**, el anfitrión elige la operación, la dificultad y el puerto y pulsa **Crear partida**. El invitado elige la facción opuesta, introduce esa IPv4 y el mismo puerto y pulsa **Conectar**.
3. Comprueba la operación y los alias y pulsa **Estoy preparado** en ambos equipos. Para adelantar las instrucciones, pulsa **Estoy listo** en las dos pantallas. Envía tráfico desde GHOST y verifica que la acción aparezca en AEGIS y que ambas estaciones vean la misma facción ganadora.
4. Si Windows bloquea la entrada, crea en el anfitrión una regla entrante personalizada para el ejecutable que está escuchando (Unity Editor en Play o el ejecutable del juego). Restringe la regla a **UDP**, al puerto elegido, a **Subred local** y al perfil **Privado**. Si los equipos están en una red de invitados que aísla clientes, usa otra red. Una prueba en `127.0.0.1` verifica dos extremos en el mismo equipo.
