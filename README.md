<div align="center">

# PROTOCOLO CERO — CYBER DUEL

**Un duelo de ciberseguridad. Dos facciones. Un objetivo: dominar el sistema.**

![Unity](https://img.shields.io/badge/Unity-6000.6.4f1-222222?logo=unity)
![Windows](https://img.shields.io/badge/Windows-x86--64-0078D4)
![Multijugador](https://img.shields.io/badge/Multijugador-LAN-16865D)
![Demo](https://img.shields.io/badge/Demo-v0.4.0-orange)

Proyecto universitario de Ingeniería de Software  
Universidad de las Fuerzas Armadas ESPE  
Asignatura: Ingeniería de Seguridad y Videojuegos

**[Descargar demo para Windows](https://github.com/Jekken12/CyberDuel/releases/tag/v0.4.0-demo)** · [Guía de juego](#cómo-jugar) · [Desarrollo](#instalación-para-desarrolladores) · [Colaboración](#organización-del-equipo)

</div>

---

## Acerca del proyecto

PROTOCOLO CERO — CYBER DUEL es un videojuego educativo de competición asimétrica 1 contra 1. Dos operadores se enfrentan dentro de sistemas operativos ficticios, mediante desafíos inspirados en conceptos de programación, redes y seguridad informática.

A diferencia de una carrera de preguntas y respuestas, los jugadores tienen objetivos distintos: uno prepara amenazas virtuales y el otro intenta neutralizarlas. Las acciones de ambos determinan el resultado de la operación.

El proyecto busca acercar la Ingeniería de Software a estudiantes de colegio y universitarios mediante una experiencia interactiva, además de servir como demostración académica de arquitectura de software, multijugador y seguridad.

## Facciones

| AEGIS — White Hat | GHOST — Black Hat |
| --- | --- |
| Operador de defensa informática. | Operador clandestino ficticio. |
| Protege sistemas, bloquea amenazas y recupera información. | Prepara amenazas simuladas e intenta superar las defensas del rival. |
| Escritorio AEGIS OS, identidad profesional. | Escritorio GHOST OS, identidad oscura. |

Ambas facciones poseen escritorios, emblemas, credenciales y desafíos propios. Sus enfrentamientos se limitan al entorno virtual del juego.

## Descargar y ejecutar la demo

La versión publicada es **v0.4.0-demo**, una versión preliminar para Windows de 64 bits.

1. Abre la [Release de Windows](https://github.com/Jekken12/CyberDuel/releases/tag/v0.4.0-demo).
2. Descarga `CyberDuel-v0.4.0-demo.zip` desde la sección **Assets** (no el ZIP de código fuente).
3. Extrae todo el contenido en una carpeta.
4. Ejecuta `CyberDuel.exe`.

No necesitas instalar Unity para jugar. Mantén juntos el ejecutable y todos los archivos y carpetas que lo acompañan.

## Cómo jugar

### Entrenamiento individual

1. Inicia el juego y selecciona **Entrenamiento** o **Iniciar operación**.
2. Accede como visitante con un alias de 2 a 20 caracteres.
3. Selecciona AEGIS o GHOST.
4. Abre **Trabajo**, selecciona una operación y dificultad e inicia el entrenamiento. La Release v0.4.0-demo solo ofrece Malware Delivery. Firewall Siege y Data Corruption están en `develop`.
5. Lee las instrucciones y espera la cuenta regresiva. Puedes pulsar **Estoy listo** para adelantarla.
6. Juega contra el rival automatizado. Al finalizar, revisa el resultado y la explicación educativa. El botón **Ayuda** permite consultar las instrucciones durante el entrenamiento.

### Cuentas de jugador (develop)

En `develop`, **Acceso** ofrece el inicio tradicional, Google, acceso biométrico, creación de cuenta, registro biométrico y modo visitante. El acceso biométrico pide autenticarse en Keycloak y verificar una captura 1:1 con DeepFace antes de elegir facción. Al entrar con Google por primera vez puedes elegir un alias público. En AEGIS y GHOST puedes pulsar tu credencial para ampliar el retrato y consultar los estados de seguridad. El modo visitante funciona sin servicios ni cámara. [Identidad local, alias y TOTP](Docs/AUTH.md) · [Registro, acceso y borrado facial](Docs/BIOMETRICS.md)

### Malware Delivery

| GHOST (atacante) | AEGIS (defensor) |
| --- | --- |
| Inspecciona los archivos virtuales y sus pistas. | Escribe los comandos de protección de la consola. |
| Arrastra los elementos válidos al paquete en el orden solicitado. | Confirma cada comando con Intro y corrige con Retroceso. |
| Envía el paquete: la transferencia tarda cinco segundos. | Cada carácter incorrecto resta cinco puntos. |
| Gana si el paquete válido llega antes de que se active la defensa. | Gana si completa las defensas a tiempo o el atacante no logra completar el ataque antes del límite. |

Cada ronda válida concede una estrella al ganador. En Principiante, las instrucciones duran 10 segundos; en Experta, 5 segundos. A continuación comienza una cuenta regresiva de tres segundos.

### Firewall Siege (develop)

GHOST combina cinco clases de paquetes virtuales entre ambas dificultades, elige rutas y administra su energía. AEGIS observa el tráfico enviado y arrastra cada paquete a **Permitir**, **Inspeccionar** o **Bloquear**. GHOST gana si la integridad llega a cero. AEGIS gana si el servidor sigue operativo al cabo de 45 segundos. Consulta [reglas, controles y pruebas](Docs/FIREWALL.md).

### Data Corruption (develop)

GHOST altera y desordena bloques virtuales y agrega señuelos. AEGIS restaura fragmentos, compara sus pistas y los arrastra al contenedor. El Host verifica con SHA-256 real que el archivo coincida antes de los 60 segundos. Consulta las [reglas y los controles](Docs/DATA.md).

### Multijugador LAN (dos computadoras)

El modo local utiliza conexión directa por IPv4 y no requiere servicios de Internet. Los dos equipos deben estar conectados a la misma red Wi-Fi, hotspot o Ethernet y ejecutar la misma versión del juego.

**Computadora anfitriona (Host)**

1. Abre una terminal y ejecuta `ipconfig`.
2. Identifica la dirección IPv4 de tu adaptador de red conectado.
3. En el juego, selecciona una facción y abre **Trabajo**.
4. Escoge la operación, la dificultad y el puerto (por defecto, **UDP 7777**).
5. Pulsa **Crear partida**.

**Segunda computadora (cliente)**

1. Selecciona la facción contraria y abre **Trabajo**.
2. Introduce la IPv4 del Host y el mismo puerto.
3. Pulsa **Conectar**.
4. Verifica la operación que eligió el Host, los alias y las facciones. Ambos jugadores deben pulsar **Estoy preparado**.
5. Lee las instrucciones. Si ambos pulsan **Estoy listo**, se adelanta la cuenta regresiva.

**Si no conecta:** comprueba la IP, el puerto y la red; evita redes de invitados con aislamiento de clientes. Si Windows bloquea la entrada, autoriza únicamente el ejecutable que actúa como Host, el puerto UDP seleccionado, la subred local y el perfil privado en una red de confianza. No desactives el firewall.

> La dirección `127.0.0.1` solo permite probar dos procesos en el mismo equipo. Para otra computadora se necesita la IPv4 de red del anfitrión.

Consulta la [guía técnica LAN](Docs/NETWORK.md) para más información.

## Estado de la versión v0.4.0-demo

| Funcionalidad | Estado |
| --- | --- |
| Menú cinematográfico, transición, música y sonidos | Implementado |
| Escritorios AEGIS OS y GHOST OS | Implementado |
| Acceso de visitante y credenciales de juego | Implementado |
| Entrenamiento y duelo LAN de Malware Delivery | Implementado |
| Sala para dos jugadores e instrucciones sincronizadas | Implementado |
| Autoridad del Host sobre acciones, tiempo y resultados | Implementado |
| Compilación Windows x86-64 | Publicada |
| Verificación entre dos computadoras físicas | Pendiente |
| Descubrimiento automático LAN y Photon Fusion | Planificado |
| Registro de cuentas, DeepFace y TOTP | Planificado |
| Backend criptográfico y alta disponibilidad | Planificado |

### Minijuegos

| Operación | Mecánica | Concepto educativo | Estado |
| --- | --- | --- | --- |
| Malware Delivery | Envío de archivos virtuales contra defensa mediante comandos | Protección y cuarentena | Jugable |
| Firewall Siege | Tráfico virtual en tres rutas contra inspección y filtrado defensivo | Redes y firewall | Jugable en `develop` |
| Crypto Lockdown | Construcción de circuitos de bloqueo y recuperación autorizada | Cifrado y claves | Planificado |
| Data Corruption | Sabotaje y reconstrucción de un archivo virtual | Integridad y SHA-256 real | Jugable en `develop` |
| System Blackout | Interrupción simulada de nodos y recuperación de rutas | Confianza y disponibilidad | Planificado |

El formato final contempla cinco rondas y una estrella por ronda ganada. La Release v0.4.0-demo contiene Malware Delivery. En `develop`, Malware Delivery, Firewall Siege y Data Corruption son rondas independientes.

## Tecnologías

| Actualmente utilizadas | Integraciones previstas |
| --- | --- |
| Unity 6000.6.4f1 y C# | Photon Fusion 2 para partidas por Internet |
| Universal Render Pipeline (URP 17.6.0) | Despliegue de identidad para otros equipos por HTTPS |
| UI Toolkit y TextMeshPro | Integración de Google pendiente de credenciales |
| Input System 1.20.0 y DeepFace SFace en CPU | Validación de resistencia a suplantación con cámaras de la exposición |
| Netcode for GameObjects 2.13.3 y Unity Transport 6.6.0 | AES-256-GCM, RSA-OAEP, RSA-PSS y X.509 |
| Keycloak con OpenID Connect, PKCE y TOTP. Fotografía autorizada y verificación facial 1:1 en `develop` | Despliegue HTTPS de la integración facial |
| FastAPI y PostgreSQL en Docker Compose | Registro autoritativo de resultados |
| SHA-256 en Data Corruption | Integración criptográfica con el backend |
| Git y GitHub | HTTPS/TLS, Ubuntu Server y Keepalived |

## Instalación para desarrolladores

**Requisitos:** Git, Unity Hub, Unity Editor 6000.6.4f1 y soporte de compilación para Windows si se desea generar un ejecutable.

Clona el repositorio:

```bash
git clone https://github.com/Jekken12/CyberDuel.git
cd CyberDuel
git switch develop
```

En Unity Hub, selecciona **Add / Agregar proyecto desde disco** y abre la carpeta `CyberDuel`. Utiliza la versión indicada en `ProjectSettings/ProjectVersion.txt`. Unity resolverá las dependencias de `Packages/manifest.json`.

Abre `Assets/Scenes/ProtocoloCero.unity` y pulsa **Play**. La escena `DuelArena.unity` corresponde al prototipo anterior y se conserva como referencia.

Para probar cuentas y biometría, inicia Docker Desktop y ejecuta `powershell -NoProfile -ExecutionPolicy Bypass -File infra/Start-Identity.ps1`. Abre la escena principal en Unity o usa `Builds/Development/CyberDuel.exe` después de compilar desde **Cyber Duel → Compilar desarrollo para Windows**. [Guía de identidad](Docs/AUTH.md) · [Biometría y pruebas](Docs/BIOMETRICS.md)

Para compilar, abre **File → Build Profiles**, selecciona Windows de 64 bits y comprueba que `ProtocoloCero.unity` sea la primera escena habilitada. Guarda la compilación dentro de `Builds/`, que no se versiona en Git.

## Estructura del proyecto

```text
CyberDuel/
├── Assets/
│   ├── Art/                        # Imágenes originales y recursos artísticos
│   ├── CyberDuel/
│   │   ├── Editor/                  # Herramientas y generación de escenas
│   │   └── V4/
│   │       ├── Shell/               # Menú, escritorio, ventanas y navegación
│   │       ├── Operations/          # Minijuegos, reglas y sesiones
│   │       └── Networking/          # Sala LAN y transporte
│   └── Scenes/
│       ├── ProtocoloCero.unity       # Escena principal
│       └── DuelArena.unity           # Prototipo anterior
├── Docs/                           # Arquitectura, red, tareas y licencias
├── Packages/                       # Dependencias de Unity
├── ProjectSettings/                # Configuración compartida
├── Tools/                          # Herramientas auxiliares
├── AGENTS.md                       # Instrucciones de desarrollo asistido
└── README.md
```

### Dónde modificar el juego

| Cambio deseado | Ubicación o punto de entrada |
| --- | --- |
| Menú, credenciales, escritorio, ventanas y temas | `Assets/CyberDuel/V4/Shell/` |
| Fondos, imágenes y recursos artísticos | `Assets/Art/` y catálogo de medios; consulta el inventario para las rutas concretas |
| Reglas, dificultad, penalizaciones y nuevos minijuegos | `Assets/CyberDuel/V4/Operations/` y registro en `OperationCatalog` |
| Sala de espera, conexión y sincronización | `Assets/CyberDuel/V4/Networking/` |
| Escena principal y su generación | `Assets/Scenes/ProtocoloCero.unity` y `V4SceneBuilder` |
| Seguridad e integraciones de identidad | `Docs/` y futuros servicios separados del cliente Unity |

Antes de modificar una escena generada, identifica si el cambio debe hacerse en el constructor o en los componentes que la generan, para evitar perderlo al regenerar.

Los módulos de juego deben reutilizar los contratos `IOperationModule`, `IOperationScreen` e `IOperationSession`. La interfaz envía intenciones; el árbitro del Host decide el resultado. No dupliques esta lógica en cada cliente.

## Organización del equipo

El trabajo se divide entre tres integrantes, de acuerdo con [Docs/TASKS.md](Docs/TASKS.md):

| Integrante | Responsabilidad | Rama propuesta |
| --- | --- | --- |
| 1 | Arte, UX/UI, escritorios, recursos y escena principal | `feature/estacion` |
| 2 | Minijuegos, reglas, pruebas y multijugador | `feature/operaciones` |
| 3 | Identidad, backend, criptografía e infraestructura | `feature/identidad` |

Solo el integrante responsable de la estación debe modificar o regenerar la escena principal, salvo coordinación previa. Los cambios compartidos en contratos o paquetes deben acordarse antes de integrarlos.

### Flujo de trabajo con GitHub

- `main`: versiones revisadas y aptas para publicar. No trabajar directamente aquí.
- `develop`: integración de las nuevas funcionalidades.
- `feature/*`: ramas independientes por tarea o integrante.
- `v0.4.0-demo`: etiqueta de recuperación de la primera demo; no modificar ni mover.

El propietario del repositorio debe invitar a los compañeros como colaboradores con permisos de escritura. Si no tienen dichos permisos, pueden trabajar en un fork y abrir un Pull Request.

**Crear una rama de trabajo** (ejemplo para el integrante 2):

```bash
git switch develop
git pull --ff-only origin develop
git switch -c feature/operaciones
```

Si la rama ya existe en el remoto, utiliza `git fetch origin` y `git switch --track origin/feature/operaciones` en lugar de crear otra.

**Guardar y subir cambios:**

```bash
git status
git add <archivos-modificados>
git diff --cached --stat
git commit -m "feat: implementar firewall siege"
git push -u origin feature/operaciones
```

Reemplaza `<archivos-modificados>` por las rutas reales, incluyendo los `.meta` correspondientes. En GitHub, abre un **Pull Request** desde tu rama hacia `develop`. Revisa y prueba el cambio antes de fusionarlo. Para actualizar tu rama con cambios de otros integrantes, guarda primero tu trabajo y luego integra `origin/develop`, resolviendo conflictos de forma coordinada.

Cuando una versión integrada esté probada, abre un Pull Request de `develop` a `main` y publica una nueva etiqueta y Release si corresponde. Evita `force push` y no sobrescribas las versiones de respaldo.

### Qué subir y qué excluir

| Incluir | No incluir |
| --- | --- |
| `Assets/` y sus `.meta` | `Library/`, `Temp/`, `Logs/` |
| `Packages/` y su archivo de bloqueo | `Builds/`, `UserSettings/` |
| `ProjectSettings/` | Archivos temporales del IDE |
| `Docs/`, `Tools/` y código propio | Contraseñas, tokens, claves privadas, archivos `.env` reales o datos biométricos |

Las compilaciones se distribuyen como archivos ZIP en GitHub Releases, no como parte del código fuente. Revisa `.gitignore` y las licencias de cualquier nuevo recurso antes de publicar.

## Pruebas y seguridad

La demo cuenta con pruebas automatizadas de reglas y flujo LAN. Según el informe de validación de esta versión, se aprobaron seis pruebas dirigidas y se verificaron dos procesos independientes en un mismo equipo con un resultado sincronizado. El ejecutable Windows también superó una comprobación de arranque. Esto no equivale a haber validado una partida entre dos computadoras físicas.

Para ejecutar las pruebas desde Unity, abre **Window → General → Test Runner**, o consulta los comandos en [Docs/V4.md](Docs/V4.md).

- Todos los ataques y comandos de juego son simulaciones; no se ejecuta malware ni se atacan redes reales.
- La credencial de visitante no representa una identidad verificada y no requiere capturas biométricas.
- El Host decide las acciones y resultados, pero un anfitrión que controla su proceso podría manipularlos. La competición de alta confianza requeriría un árbitro dedicado.
- Las futuras verificaciones faciales se limitarán a participantes autorizados, con una alternativa no biométrica. No deben recopilarse datos de menores para jugar como visitantes.

## Documentación

- [Guía de la versión V4](Docs/V4.md)
- [Reglas y pruebas de Firewall Siege](Docs/FIREWALL.md)
- [Reconstrucción y verificación de Data Corruption](Docs/DATA.md)
- [Identidad local, Keycloak y perfiles](Docs/AUTH.md)
- [Verificación facial y credenciales](Docs/BIOMETRICS.md)
- [Arquitectura y conexión LAN](Docs/NETWORK.md)
- [Distribución de tareas](Docs/TASKS.md)
- [Créditos y licencias de recursos](Docs/ASSET_CREDITS.md)
- [Inventario de recursos artísticos](Docs/ASSET_INVENTORY.md)

## Créditos y licencias

Desarrollado como proyecto académico de Ingeniería de Software de la Universidad de las Fuerzas Armadas ESPE, por un equipo de tres integrantes.

El arte original se preparó para el proyecto con asistencia de generación de imágenes. Se utilizan también recursos de Lucide, Inter, IBM Plex Mono, Kenney y otros autores documentados en [ASSET_CREDITS.md](Docs/ASSET_CREDITS.md). Cada recurso conserva sus condiciones de licencia correspondientes.

El carácter público del repositorio no implica una licencia general de libre reutilización del código o de todos los recursos. No se declara una licencia global hasta que el equipo la defina.

---

<div align="center">

**AEGIS vs. GHOST — ¿Podrás defender el sistema?**

[Probar la demo](https://github.com/Jekken12/CyberDuel/releases/tag/v0.4.0-demo) · [Reportar un problema](https://github.com/Jekken12/CyberDuel/issues)

</div>
