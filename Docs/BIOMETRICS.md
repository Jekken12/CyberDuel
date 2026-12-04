# Biometría facial y credencial

## Preparar la demostración

1. Inicia Docker Desktop con contenedores Linux y ejecuta desde la raíz:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File infra/Start-Identity.ps1
   ```

2. El primer arranque instala los paquetes fijados del backend en Python 3.12 y descarga aproximadamente 43 MB de pesos oficiales. Los pesos se comprueban con SHA-256 y se conservan en `cyberduel-identity_deepface-models`. Su descarga requiere internet. La inferencia y el almacenamiento operan en el equipo local.
3. Abre `Assets/Scenes/ProtocoloCero.unity` en Unity 6000.6.4f1 o ejecuta `Builds/Development/CyberDuel.exe`. Para reconstruir ese ejecutable, usa **Cyber Duel → Compilar desarrollo para Windows**.

Para ejecutar Unity, Docker, PostgreSQL y Keycloak en paralelo, reserva como punto de partida 16 GB de RAM en el equipo y 4 GB y dos núcleos para Docker. Usa una webcam con captura de 640 × 480 o superior. La primera inferencia incluye la carga de los modelos en memoria.

## Registro y acceso desde la pantalla inicial

1. Para crear una cuenta, pulsa **Registrar identidad biométrica**, propone un alias y continúa al formulario de Keycloak. El navegador gestiona el usuario, la contraseña y los datos exigidos por el realm. Keycloak solicita TOTP únicamente si la política aplicable lo requiere.
2. Al volver, guarda el alias, lee el consentimiento para adultos y elige **Autorizar cámara**. Captura un solo rostro y confirma. Cuando aparezca **Usuario registrado correctamente**, pulsa **Finalizar registro** y confirma el cierre en el navegador. Unity vuelve al acceso para que puedas iniciar sesión por cualquiera de las modalidades compatibles.
3. Si ya tienes un rostro registrado, pulsa **Acceso biométrico**. Identifica tu cuenta en Keycloak, completa los factores que pida y autoriza la webcam en Unity. Una coincidencia habilita **Elegir facción**. Si falla, toma otra captura dentro del límite de intentos o vuelve al acceso. Si la cuenta carece de rostro, entra por **Iniciar sesión** y regístralo en **Perfil** o **Identidad**.

## Herramientas del escritorio

1. Inicia sesión por contraseña o Google y completa el desafío TOTP que solicite Keycloak. Elige una facción. **Continuar como visitante** permite usar todas las operaciones sin cámara y sin servicios.
2. Abre **Perfil** en AEGIS o **Identidad** en GHOST y pulsa **Registrar rostro**. Lee para qué se usa el retrato y la representación facial. El registro es voluntario y se reserva a personas de al menos 18 años. Durante la exposición, ofrece el modo visitante o el acceso de cuenta sin registro facial a menores.
3. Marca el consentimiento y pulsa **Autorizar cámara**. Permite el acceso en Windows si aparece la solicitud. Si hay varias cámaras, selecciona la que usarás. Con buena luz, centra un solo rostro dentro del marco. Pulsa **Capturar**, revisa la imagen y pulsa **Confirmar registro**. Puedes elegir **Repetir captura** u **Omitir**.
4. Comprueba **Rostro registrado** en la credencial superior derecha. Pulsa la tarjeta para ampliar el retrato y consultar los detalles de seguridad. Desde **Perfil** o **Identidad**, usa **Cambiar facción** con la sala LAN cerrada. La credencial de la otra estación usa la misma fotografía y actualiza el rol ficticio de White Hat o Black Hat.
5. Pulsa **Verificar identidad facial** y autoriza una captura nueva. La credencial muestra **Identidad facial verificada en esta sesión** al recibir una coincidencia del servidor. Si falla, vuelve a capturar dentro del límite de intentos. Al iniciar otra sesión, la cuenta conserva el registro y debe realizar una nueva verificación.
6. Pulsa **Eliminar datos biométricos → Eliminar datos**. Se borran el retrato, la representación y las verificaciones faciales asociadas a ese registro. Ambas facciones vuelven al avatar de catálogo.

## Modelos y almacenamiento

| Componente | Uso | Licencia de origen |
| --- | --- | --- |
| DeepFace 0.0.104 | Canal local de detección, alineación y representación | [MIT](https://github.com/serengil/deepface/blob/master/LICENSE) |
| SFace 2021dec | Representación de 128 valores. Coincidencia si la distancia coseno es ≤ 0,593, el umbral de SFace en la versión fijada de DeepFace | [OpenCV Zoo, Apache 2.0](https://github.com/opencv/opencv_zoo/blob/main/models/face_recognition_sface/LICENSE) |
| YuNet 2023mar | Detección del rostro y puntos de alineación | [OpenCV Zoo, MIT](https://github.com/opencv/opencv_zoo/blob/main/models/face_detection_yunet/LICENSE) |
| MiniFASNet V2 y V1SE | Detección complementaria de suplantación en una imagen. Se usan las conversiones ONNX publicadas por DeepFace | [MiniVision, Apache 2.0](https://github.com/minivision-ai/Silent-Face-Anti-Spoofing/blob/master/LICENSE) · [Pesos ONNX](https://github.com/serengil/deepface_models/releases/tag/v1.0) |

El backend usa ONNX Runtime 1.23.2 con `CPUExecutionProvider`, OpenCV contrib headless 4.12.0.88, NumPy 2.2.6, Pillow 12.2.0 y `cryptography` 46.0.5. Este conjunto de modelos funciona sin TensorFlow, Keras, PyTorch ni GPU.

- FastAPI lee JPEG o PNG de un solo fotograma, hasta 1,5 MB y 2,1 megapíxeles. Exige exactamente un rostro con una detección de al menos 80 × 80 píxeles. Por cuenta, acepta hasta cinco solicitudes de captura en una ventana de diez minutos, con dos segundos entre solicitudes. Un proceso auxiliar serializa la inferencia y se termina si supera 40 segundos.
- PostgreSQL conserva la representación y un JPEG recortado sin metadatos. Cada valor se cifra con AES-256-GCM, un nonce aleatorio de 96 bits y datos autenticados que incluyen emisor, sujeto, modelo y propósito. La clave local `BIOMETRICS_KEY_HEX` queda en `infra/.env`. Conserva el valor mientras existan registros. Si se pierde, habrá que eliminar y volver a registrar los rostros.
- El retrato se entrega al titular autenticado y se mantiene en memoria en Unity durante la sesión. Las capturas de verificación se procesan en memoria. Evita conservar copias de volúmenes con registros de la exposición. El borrado en la API elimina los registros activos. Una copia previa de PostgreSQL o su WAL sigue su propia política de retención.
- La evaluación de suplantación es pasiva. Su precisión depende de la cámara, la luz, el ángulo y el tipo de presentación. La declaración de mayoría de edad la hace el participante. Usa la biometría como complemento del acceso de cuenta. Para exponer la API fuera de loopback, despliega HTTPS y valida la retención y controles de acceso del entorno.

## API

| Método | Ruta | Resultado |
| --- | --- | --- |
| GET | `/me/face` | Estado del rostro y disponibilidad de configuración |
| POST | `/me/face/enroll` | Registra la representación y el retrato de la cuenta |
| POST | `/me/face/verify` | Compara la captura con la referencia de la cuenta |
| POST | `/me/face/access/challenge` | Emite un reto de un solo uso para la cuenta y sesión autenticadas |
| POST | `/me/face/access/verify` | Consume el reto, compara la captura y autoriza el acceso facial si hay coincidencia |
| GET | `/me/face/photo` | JPEG privado del titular, con `Cache-Control: private, no-store` |
| DELETE | `/me/face` | Elimina la referencia, la foto y las verificaciones |

Todas las rutas validan el token de acceso de Keycloak. Las peticiones de captura envían la imagen como cuerpo y `X-Face-Consent: adult-v1` tras el consentimiento. El emisor, el sujeto y el identificador de sesión se toman del token firmado. La coincidencia persiste para esa sesión hasta que expira el token, se borra el rostro o una comparación posterior de la sesión difiere. TOTP se muestra como comprobado solo con el método `otp` en el `amr` firmado.

El acceso inicial también envía `X-Face-Challenge`. El reto caduca en un máximo de 90 segundos y la API bloquea el reenvío de los mismos bytes en una sesión mediante un HMAC ligado a esa cuenta y sesión. Las marcas expiran con la sesión y se limpian en el siguiente acceso biométrico de la cuenta o al borrar el registro. MiniFASNet aplica una comprobación pasiva. Volver a codificar una imagen o presentarla ante la cámara son escenarios distintos que requieren validar la resistencia con los dispositivos de la demostración.

## Verificación en el equipo de presentación

- Carga los modelos y ejecuta las pruebas de backend:

  ```powershell
  docker compose --env-file infra/.env -f infra/docker-compose.yml exec -T api python -m app.face_engine
  docker compose --env-file infra/.env -f infra/docker-compose.yml exec -T api python -m unittest discover -s tests
  ```

- La prueba de modelos admite un directorio local con imágenes autorizadas mediante `CYBERDUEL_FACE_FIXTURES`. Coloca `first.jpg`, `same.jpg` de la misma persona o identidad ficticia, `other.jpg` de otra y `multiple.jpg` con dos rostros visibles. Pon el directorio fuera del repositorio o en `PrivateData`.

  ```powershell
  $fixtures = (Resolve-Path PrivateData/faces).Path
  docker run --rm --mount "type=bind,source=$fixtures,target=/fixtures,readonly" --mount "type=volume,source=cyberduel-identity_deepface-models,target=/var/lib/deepface,readonly" -e CYBERDUEL_FACE_FIXTURES=/fixtures cyberduel-identity-api python -m unittest discover -s tests
  ```

- En Windows, comprueba con una webcam física el permiso, la selección de dispositivo, la vista previa, la repetición, la coincidencia con un adulto que haya consentido, la actualización del retrato en ambas facciones y el borrado. Repite el acceso con Google y TOTP. Para confirmar el flujo de visitante, detén FastAPI y entra como visitante en cualquiera de las estaciones.
