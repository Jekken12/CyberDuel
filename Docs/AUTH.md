# Identidad de Cyber Duel

Esta fase ofrece cuentas locales con Keycloak, perfiles con FastAPI y almacenamiento persistente en PostgreSQL. En Unity, **Continuar como visitante** funciona sin estos servicios. La captura y verificación facial están reservadas para una fase posterior.

## Arrancar y detener

Desde la raíz del proyecto, con Docker Desktop abierto en modo contenedores Linux:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File infra/Start-Identity.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File infra/Stop-Identity.ps1
```

El primer arranque genera cuatro valores independientes con un generador criptográfico y los guarda en `infra/.env`, excluido de Git. Conserva ese archivo mientras uses el volumen `cyberduel-identity_postgres-data`. El script de parada elimina los contenedores y conserva el volumen. La importación inicial del realm y la preparación de PostgreSQL ocurren en el primer arranque. Los cambios administrativos posteriores se guardan en la base de datos.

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
3. Vuelve a Unity después del callback. El juego valida la sesión, obtiene el perfil de FastAPI y permite elegir AEGIS o GHOST. La credencial muestra el alias del perfil, avatar autorizado, facción, ID, estado de autenticación, rango y victorias. Las victorias locales se muestran por separado de las estadísticas registradas.
4. Abre **Perfil** o **Identidad → Gestión de cuenta** para gestionar la cuenta en el navegador. En **Seguridad de la cuenta → Inicio de sesión**, configura **Authenticator application** para enrolar TOTP. Escanea el código solo en tu aplicación de autenticación e introduce el primer código en Keycloak. Unity no indica que TOTP esté activo.
5. Usa **Cerrar sesión** en el escritorio y confirma en el navegador. La estación descarta la sesión local de inmediato. Si cierras la pestaña antes de confirmar, Keycloak puede mantener su sesión. FastAPI valida los JWT en cada petición, pero el cierre de Keycloak no revoca instantáneamente un JWT ya emitido. Su vigencia es de hasta 15 minutos. Unity exige iniciar sesión otra vez al expirar.

El cliente público `cyberduel-unity` usa Authorization Code con PKCE S256, `state`, `nonce` y el callback exacto `http://127.0.0.1:8765/callback`. El retorno de cierre es `http://127.0.0.1:8765/logout`. La estación abre el navegador del sistema y no guarda tokens en archivos ni preferencias.

## Google

Google queda pendiente de credenciales externas. Keycloak actúa como intermediario de identidad, por lo que Google redirige a Keycloak y no al callback nativo de Unity.

1. En Google Cloud crea un proyecto y abre **Google Auth Platform**. Configura **Branding** con el nombre y contactos de la aplicación. Selecciona audiencia externa si corresponde, deja la app en pruebas durante la demostración y agrega en **Audience → Test users** las cuentas que probarán el acceso.
2. En **Clients**, crea un cliente OAuth de tipo **Web application**. En **Authorized redirect URIs**, registra exactamente:

   `http://localhost:8080/realms/cyberduel/broker/google/endpoint`

3. Entra a la consola local de Keycloak. Selecciona **cyberduel → Identity providers → Google** con el alias `google`. Copia el Client ID y Client Secret en Keycloak y guarda. Deja desactivada la opción de almacenar tokens de Google y comprueba que el proveedor esté habilitado. Mantén las credenciales en Keycloak local. No copies el JSON de Google Cloud al repositorio.
4. Cambia `GOOGLE_CONFIGURED=true` en `infra/.env` y ejecuta otra vez el script de inicio para actualizar FastAPI. Este indicador solo confirma que el operador configuró el proveedor. Unity exige una sesión válida de Keycloak y un perfil autenticado incluso si el indicador está habilitado.
5. En Unity pulsa **Continuar con Google**. Confirma que el navegador muestra Google y vuelve al juego solo si el acceso concluyó. Si no hay credenciales, la opción informa que la integración está pendiente.

Referencias: [OAuth web y redirecciones de Google](https://developers.google.com/identity/protocols/oauth2/web-server), [configuración del servidor Keycloak](https://www.keycloak.org/docs/latest/server_admin/) y [endpoints OIDC](https://www.keycloak.org/securing-apps/oidc-layers).

## API, perfiles y siguiente fase

- `GET /health` comprueba la base y el proveedor. `GET /me` devuelve el perfil autenticado. `PUT /me/profile` admite `alias`, `faction` y un avatar de catálogo (`generic`, `shield` o `fingerprint`). La facción es una preferencia del juego y no concede permisos.
- Se valida RS256 mediante JWKS, emisor, audiencia `cyberduel-api`, cliente autorizado, expiración y alcance `cyberduel-profile`. PostgreSQL identifica la cuenta por emisor y sujeto. FastAPI no recibe contraseñas. La API impide editar estadísticas, rango o estado facial desde Unity. En esta fase no existe un árbitro autorizado que persista victorias LAN.
- El perfil tiene un estado facial controlado por el servidor. En esta fase su único valor es `not_enrolled`. La fase siguiente deberá agregar endpoints separados para consentimiento voluntario de adultos, captura con `WebcamTexture`, enrolamiento y verificación 1:1 de la cuenta autenticada, detección complementaria de suplantación, publicación de foto autorizada y borrado. Los datos necesitarán un almacén privado y una política de retención. Esta fase ofrece avatares de catálogo y no recoge fotografías.

## Pruebas dirigidas

```powershell
docker compose --env-file infra/.env -f infra/docker-compose.yml exec -T api python -m unittest discover -s tests
```

La prueba de Unity `IdentityStationTests` requiere el stack local y el argumento `-cyberIdentityLive`. Usa cuentas ficticias y automatiza los formularios de Keycloak. Las regresiones de entrenamiento pueden ejecutarse después de detener los servicios para comprobar el acceso de visitante.
