# Seguridad e identidad de Cyber Duel

## Casa abierta

El modo visitante utiliza un alias público y un avatar genérico. Su credencial puede mostrar la facción, el rango de juego y los resultados de la sesión. El emblema identifica a una facción ficticia. El alias, el emblema y una conexión LAN nunca acreditan la identidad de una persona.

Los comandos de Malware Delivery alimentan un intérprete cerrado de reglas de juego. Un archivo es una entrada de un catálogo en memoria. Sus nombres, extensiones y miniaturas pertenecen al juego. El entrenamiento se resuelve con un rival local y sus resultados se distinguen de los duelos entre personas.

Los paquetes de Firewall Siege son registros de juego en memoria. Sus tres rutas, señales y sellos son ficticios. La LAN transmite intenciones y estados de la ronda entre los jugadores.

Data Corruption calcula SHA-256 real en el Host de Unity sobre bytes de demostración en memoria. La huella verifica la integridad del archivo de esa ronda. La integración con FastAPI queda para una etapa posterior.

## Límites de confianza

| Frontera | Dato aceptado | Decisión |
|---|---|---|
| UI a árbitro | Pulsación, carácter, selección, cambio de ranura, envío, contramedida o clasificación de un paquete virtual | El árbitro comprueba rol, fase, catálogo, reloj, disponibilidad y, según la operación, orden, energía y vigencia del paquete. |
| Cliente a Host | Acciones y confirmación de preparado | El Host asigna el rol por conexión, valida y distribuye el estado. |
| Host a cliente | Reloj, cambios de fase, puntuación y desenlace | El cliente presenta la decisión del Host. |
| Visitante a identidad real | Elección expresa del flujo de cuenta en una versión futura | El servicio de identidad verificará la autenticación. |

Un jugador que controla el Host también controla el proceso que arbitra la partida. Puede alterar el reloj y los resultados. Para una competición con premios o clasificaciones persistentes, el árbitro deberá ejecutarse en infraestructura dedicada bajo control del organizador. El servidor de clasificación deberá aceptar resultados únicamente de árbitros inscritos. Una desconexión de ese árbitro requiere anular la partida cuando falte un resultado confirmado.

## Integración posterior de cuentas

1. Unity será un cliente público. Abrirá el navegador del sistema para el flujo OpenID Connect de Keycloak con código de autorización y PKCE S256, un desafío nuevo por intento, redirección registrada, `state` y `nonce`. Keycloak administrará el alta y las contraseñas. [Endpoints de Keycloak](https://www.keycloak.org/securing-apps/oidc-layers) · [Recomendaciones OAuth](https://datatracker.ietf.org/doc/html/rfc9700)
2. FastAPI validará firma, emisor, audiencia, vigencia y permisos antes de consultar PostgreSQL. El identificador del perfil estará ligado al par emisor y sujeto. Las pantallas de Unity solicitarán estado al servicio. Las credenciales públicas del cliente y las claves del servidor tendrán ciclos de vida separados.
3. Keycloak ofrecerá TOTP como segundo factor opcional, compatible con Google Authenticator. El enrolamiento exigirá confirmar un código. El servicio limitará intentos, impedirá reutilizar un código ya aceptado y ofrecerá recuperación controlada. La semilla pertenece al proveedor de identidad. [RFC 6238](https://datatracker.ietf.org/doc/html/rfc6238)
4. El participante autorizado podrá solicitar verificación facial **1:1** de su cuenta previamente enrolada. El servidor emitirá un reto breve de presencia con caducidad y uso único, comprobará calidad de captura, aplicará detección de suplantación y comparará con la referencia de esa cuenta. Las pruebas de aceptación incluirán fotografía impresa, pantalla, repetición de vídeo, iluminación variable y rechazos de usuarios genuinos. El equipo deberá medir y ajustar umbrales en el equipo de la demostración. DeepFace aporta modelos de comparación y comprobaciones antispoofing. La resistencia del flujo completo necesita evaluación propia. [DeepFace](https://github.com/serengil/deepface)
5. El enrolamiento y la eliminación de referencias requerirán autorización y una política de retención explícita. Los invitados y estudiantes podrán completar la demostración con el avatar genérico. Las plantillas faciales deberán tratarse como información sensible, incluso cuando ya se haya descartado la fotografía.

## Criptografía e infraestructura previstas

- Los ejercicios usarán documentos autorizados de demostración. Para cifrar un documento, el backend generará una clave de contenido y un nonce único por clave con un generador criptográfico. AES-256-GCM autenticará el contenido y los metadatos asociados. RSA-OAEP con SHA-256 envolverá la clave de contenido para el destinatario. El receptor verificará la etiqueta antes de liberar el texto claro. [NIST SP 800-38D](https://csrc.nist.gov/pubs/sp/800/38/d/final) · [RFC 8017](https://www.rfc-editor.org/rfc/rfc8017)
- SHA-256 identificará el contenido. RSA-PSS firmará un manifiesto versionado. El receptor verificará firma, certificado X.509, propósito de uso, cadena de confianza y vigencia conforme a la política de la demostración. La identidad no se deduce de un hash sin firma.
- FastAPI, Keycloak y PostgreSQL se desplegarán en Ubuntu Server. HTTPS/TLS protegerá el tráfico entre clientes y servicios. Las claves privadas, credenciales de base de datos y referencias biométricas se custodiarán fuera de Unity y Git, con acceso mínimo, rotación y registros de auditoría sin muestras, tokens o secretos.
- Keepalived gestionará una IP virtual y comprobaciones de salud entre nodos. La alta disponibilidad de PostgreSQL necesita además réplica, selección segura de primario, prevención de doble primario y pruebas de restauración.
- La rama de infraestructura deberá aportar pruebas de caducidad y revocación, suplantación de identidad, pérdida de nodo, recuperación y exclusión de datos sensibles en registros y artefactos antes de habilitar los controles de cuenta en el juego.
