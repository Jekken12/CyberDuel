# Identidad de Cyber Duel

La estación ofrece cuentas locales con Keycloak, perfiles con FastAPI y almacenamiento persistente en PostgreSQL. Las cuentas de participantes adultos pueden usar la captura facial voluntaria después de autenticarse. **Continuar como visitante** funciona sin estos servicios. [Biometría, consentimiento y borrado](BIOMETRICS.md)

## Arrancar y detener

Desde la raíz del proyecto, con Docker Desktop abierto en modo contenedores Linux:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File infra/Start-Identity.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File infra/Stop-Identity.ps1
```

El primer arranque genera los secretos de identidad y la clave AES-256 en `infra/.env`, excluido de Git. Para una instalación existente, añade la clave biométrica si falta. Conserva el archivo junto con el volumen `cyberduel-identity_postgres-data`. El inicio prepara los pesos oficiales de DeepFace en un segundo volumen. Para arrancar solo la identidad sin descargar modelos, pasa `-SkipFaceModels` al script. La parada conserva ambos volúmenes y la configuración persistente de Keycloak.

| Servicio | Dirección local |
| --- | --- |
| Keycloak y consola administrativa | `http://localhost:8080` |
| Gestión de cuenta | `http://localhost:8080/realms/cyberduel/account/` |
| FastAPI | `http://127.0.0.1:8000/health` |
| PostgreSQL | Accesible únicamente dentro de Docker |

El usuario de administración local es `local-admin`. Su contraseña está en `KEYCLOAK_ADMIN_PASSWORD` del archivo local. Los puertos publicados se enlazan a loopback. HTTP se utiliza solo para la demostración local. Para usar la identidad desde otros equipos se requiere un despliegue separado con HTTPS válido, URLs externas coherentes, reglas de red y administración accesible únicamente en una red privada. Esta fase no incluye ese despliegue.

## Registrar, entrar y salir

1. Abre `Assets/Scenes/ProtocoloCero.unity` en Unity 6000.6.4f1 y pulsa **Play → Iniciar operación**.
2. En **Acceso**, pulsa **Crear cuenta**. Completa el registro en la página de Keycloak que abre el navegador. Usa un alias o usuario de prueba sin datos personales. La demo local exige 12 caracteres de contraseña y no envía verificación por correo ni recuperación. Para repetir el acceso pulsa **Iniciar sesión** y usa usuario o correo con su contraseña.
3. Vuelve a Unity después del callback. El acceso tradicional permite elegir AEGIS o GHOST después de cargar el perfil. **Acceso biométrico** requiere además una coincidencia facial en esa sesión antes de elegir facción. **Registrar identidad biométrica** vuelve a la pantalla de acceso tras el registro y el cierre en Keycloak. Pulsa la credencial del escritorio para ampliar el retrato y consultar los estados de seguridad y las estadísticas. [Flujos biométricos](BIOMETRICS.md)
4. Abre **Perfil** o **Identidad → Gestión de cuenta** para gestionar la cuenta en el navegador. En **Seguridad de la cuenta → Inicio de sesión**, configura **Authenticator application** para enrolar TOTP. La credencial indica **TOTP comprobado** únicamente si el token de acceso firmado contiene `amr` con el método `otp`. La configuración existente puede omitir esa evidencia.
5. Usa **Cerrar sesión** en el escritorio y confirma en el navegador. La estación descarta la sesión local de inmediato. Si cierras la pestaña antes de confirmar, Keycloak puede mantener su sesión. FastAPI valida los JWT en cada petición, pero el cierre de Keycloak no revoca instantáneamente un JWT ya emitido. Su vigencia es de hasta 15 minutos. Unity exige iniciar sesión otra vez al expirar.

El cliente público `cyberduel-unity` usa Authorization Code con PKCE S256, `state`, `nonce` y el callback exacto `http://127.0.0.1:8765/callback`. El retorno de cierre es `http://127.0.0.1:8765/logout`. La estación abre el navegador del sistema y no guarda tokens en archivos ni preferencias.

El alias público admite de 2 a 20 letras, números, espacios, guiones y guiones bajos. **Perfil** o **Identidad → Modificar alias** actualiza el perfil en PostgreSQL y la credencial en Unity. El identificador de seguridad sigue siendo el emisor y sujeto firmados de Keycloak. Para perfiles anteriores a la marca de alias personalizado, el servidor compara el valor guardado con los alias predeterminados de la cuenta. Conserva los valores guardados y ofrece elegir alias a las cuentas de Google cuyo valor coincide con un predeterminado.

## Google

En una instalación nueva, Google requiere credenciales externas. Keycloak actúa como intermediario de identidad, por lo que Google redirige a Keycloak y no al callback nativo de Unity.

1. En Google Cloud crea un proyecto y abre **Google Auth Platform**. Configura **Branding** con el nombre y contactos de la aplicación. Selecciona audiencia externa si corresponde, deja la app en pruebas durante la demostración y agrega en **Audience → Test users** las cuentas que probarán el acceso.
2. En **Clients**, crea un cliente OAuth de tipo **Web application**. En **Authorized redirect URIs**, registra exactamente:

   `http://localhost:8080/realms/cyberduel/broker/google/endpoint`

3. Entra a la consola local de Keycloak. Selecciona **cyberduel → Identity providers → Google** con el alias `google`. Copia el Client ID y Client Secret en Keycloak y guarda. Deja desactivada la opción de almacenar tokens de Google y comprueba que el proveedor esté habilitado. Mantén las credenciales en Keycloak local. No copies el JSON de Google Cloud al repositorio.
4. Aplica la reparación de identidad descrita más abajo para conectar el flujo OTP al proveedor. Cambia `GOOGLE_CONFIGURED=true` en `infra/.env` y ejecuta otra vez el script de inicio para actualizar FastAPI. Este indicador solo confirma que el operador configuró el proveedor. Unity exige una sesión válida de Keycloak y un perfil autenticado incluso si el indicador está habilitado.
5. En Unity pulsa **Continuar con Google** y completa los factores solicitados. Si el perfil todavía usa un alias predeterminado, Unity muestra **Elige tu alias** antes de ofrecer AEGIS o GHOST. El formulario empieza vacío y guarda el alias en el perfil autenticado.

Referencias: [OAuth web y redirecciones de Google](https://developers.google.com/identity/protocols/oauth2/web-server), [configuración del servidor Keycloak](https://www.keycloak.org/docs/latest/server_admin/) y [endpoints OIDC](https://www.keycloak.org/securing-apps/oidc-layers).

## Reparar Account Management y aplicar OTP a Google

El import de este proyecto declara el ámbito `cyberduel-profile`. En Keycloak 26.8.2, esa configuración dejó a los clientes integrados `account` y `account-console` sin sus ámbitos estándar. El token de la consola necesita el sujeto (`sub`) y los roles de cuenta para consultar el perfil y las credenciales. La reparación restaura los ámbitos desde la instalación de la misma versión y los asigna solo a esos dos clientes. Conserva sus URI, orígenes, roles y restricciones. No concede acceso administrativo al jugador.

El flujo de navegador local ya comprueba OTP al entrar con contraseña si el usuario tiene el factor configurado. Un acceso delegado a Google no continúa ese flujo convencional. La reparación crea `cyberduel-google-otp` con un paso **OTP Form / Required** y lo asigna como **Post Login Flow** del proveedor Google. Después de una autenticación nueva con Google, se pide configurar OTP si aún no existe o proporcionar un código si ya está registrado. La reparación no toca la política TOTP, las cuentas, las credenciales OAuth ni los volúmenes. [Guía de Keycloak 26.8.2](https://www.keycloak.org/docs/26.8.2/server_admin/#_identity_broker_post_login).

Ejecuta esto desde la raíz después del primer inicio o para reparar una instalación existente. Repite la aplicación después de agregar el proveedor Google si todavía no estaba configurado.

```powershell
python infra/keycloak/repair_realm.py
python infra/keycloak/repair_realm.py --apply
python infra/keycloak/check_identity.py
```

El primer comando solo inspecciona. Los dos primeros solicitan un administrador del realm `master`, con entrada oculta para su contraseña. La última prueba crea una cuenta ficticia, calcula TOTP según RFC 6238 sin persistir su semilla y comprueba enrolamiento, rechazo, acceso posterior y Account Management. Puedes retirar después las cuentas de prueba cuyo usuario empieza por `qa-otp-` si identificas las creadas para la prueba. La prueba local no utiliza una cuenta de Google.

### En el teléfono

1. Abre un único acceso nuevo en el navegador y continúa con Google. En **Configure OTP**, agrega una nueva entrada de tipo **Basada en tiempo** en Google Authenticator. Escanea el QR de esa pantalla o utiliza la clave que muestra la opción manual del mismo formulario.
2. Introduce el código cuando acaba de aparecer y espera la confirmación de Keycloak. Si ya tienes una credencial enrolada, vuelve a usarla cuando aparezca el desafío normal de OTP. Conserva las entradas que funcionan antes de borrar duplicados.
3. Cierra sesión en Keycloak y realiza otro acceso completo. Comprueba que después de Google aparece el desafío OTP. Si vuelve a fallar, anota la hora aproximada y si era **Configure OTP** o el desafío de un dispositivo existente. No copies el QR, la semilla ni el código.

### Sustituir el administrador temporal

1. Desde una sesión administrativa válida, crea un usuario administrativo permanente en el realm **master**. Asigna el rol de realm **admin** a esa cuenta de administración y establece una contraseña nueva generada en un gestor. No añadas ese rol a usuarios de `cyberduel`.
2. Mantén la sesión existente. En una ventana privada independiente, entra con la cuenta nueva y verifica que puede abrir la administración de `master` y de `cyberduel`. Si activas TOTP en esa cuenta, prueba el inicio nuevo con el segundo factor antes de retirar el acceso anterior.
3. Desde la cuenta nueva, cambia la contraseña expuesta de la cuenta temporal por otra aleatoria, revoca sus sesiones y deshabilítala o elimínala una vez comprobado el reemplazo. Si el valor expuesto seguía en `infra/.env`, sustituye únicamente `KEYCLOAK_ADMIN_PASSWORD` por un nuevo valor aleatorio local y vuelve a iniciar el stack. Esa variable se usa al inicializar un `master` nuevo. Editarla no cambia una contraseña persistida ni debe contener la contraseña del administrador permanente.
4. Si no tienes ninguna sesión administrativa válida, usa el [procedimiento oficial de recuperación](https://www.keycloak.org/server/bootstrap-admin-recovery). Detén todos los nodos de Keycloak, deja PostgreSQL activo, crea el administrador de recuperación con `bootstrap-admin user` en un contenedor con la misma configuración de base y vuelve a iniciar Keycloak. Introduce la contraseña en el diálogo oculto. Crea y verifica luego el administrador permanente y retira el de recuperación. No uses `down -v` ni reinicialices el realm.

## API y perfiles

- `GET /health` comprueba la base y el proveedor. `GET /me` devuelve el perfil autenticado. `PUT /me/profile` admite `alias`, `faction` y un avatar de catálogo (`generic`, `shield` o `fingerprint`). La facción es una preferencia del juego y no concede permisos.
- Se valida RS256 mediante JWKS, emisor, audiencia `cyberduel-api`, cliente autorizado, expiración y alcance `cyberduel-profile`. PostgreSQL identifica la cuenta por emisor y sujeto. FastAPI no recibe contraseñas. La API impide editar estadísticas, rango o estado facial desde Unity. En esta fase no existe un árbitro autorizado que persista victorias LAN.
- El servidor devuelve `not_enrolled`, `enrolled` o `verified`. Una coincidencia se vincula al identificador de sesión firmado por Keycloak y vence con el token. [Endpoints faciales y cifrado](BIOMETRICS.md)

## Pruebas dirigidas

```powershell
docker compose --env-file infra/.env -f infra/docker-compose.yml exec -T api python -m unittest discover -s tests
```

La prueba de Unity `IdentityStationTests` requiere el stack local y el argumento `-cyberIdentityLive`. Usa cuentas ficticias y automatiza los formularios de Keycloak. Las regresiones de entrenamiento pueden ejecutarse después de detener los servicios para comprobar el acceso de visitante.
