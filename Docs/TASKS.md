# Desarrollo en tres ramas

| Integrante y rama propuesta | Archivos a su cargo | Criterio de integración |
| --- | --- | --- |
| 1 · Dirección artística y UX/UI · `feature/estacion` | `Assets/Art`, `V4/Shell`, estilos, catálogo de medios, importadores y `V4SceneBuilder` | Revisar navegación con teclado y ratón, accesibilidad de efectos, jerarquía y encuadres en ambas resoluciones. Guardar capturas reales. |
| 2 · Juego y multijugador · `feature/operaciones` | `V4/Operations`, `V4/Networking`, adaptadores de transporte, pruebas de reglas y LAN | Aplicar intenciones mediante el árbitro del host. Probar roles opuestos, duplicados, plazos, desconexión y resultados. |
| 3 · Identidad e infraestructura · `feature/identidad` | Futuros servicios fuera de Assets, despliegue y contratos de identidad en Docs | Documentar consentimiento y retención, probar OIDC/PKCE y TOTP antes de mostrar identidad verificada. Separar secretos del proyecto. |

Las rutas abreviadas `V4/` parten de `Assets/CyberDuel/`. Solo el integrante 1 modifica o regenera la escena principal. El integrante 2 integra los minijuegos mediante `IOperationModule`, `IOperationScreen` e `IOperationSession`. El escritorio consume el estado de `LanRoom`; los mensajes de transporte representan acciones y estados autoritativos. Los módulos posteriores se registran en `OperationCatalog` al tener un desafío jugable y una prueba de resolución.

El contrato futuro de perfil entregará un identificador opaco, alias, avatar autorizado y nivel de autenticación comprobado por el servicio. Mientras se utiliza Visitante, el escritorio conserva el alias y las victorias en memoria. Coordinar cambios en contratos mediante una revisión de interfaz antes de integrar las ramas. El archivo de bloqueo de paquetes se actualiza junto con el cambio de dependencias que lo origina.

