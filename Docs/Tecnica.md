# PROTOCOLO CERO · CYBER DUEL

## Jugar

Abrir `Assets/Scenes/DuelArena.unity` en Unity 6000.6.4f1 y pulsar Play. White Hat ocupa el terminal azul. Black Hat compite desde el terminal rojo. Cada ronda muestra una secuencia que hay que copiar y confirmar con Intro antes de que Black Hat termine. Se aceptan mayúsculas y minúsculas. Retroceso borra el último carácter. Un envío incorrecto permite seguir corrigiendo mientras quede tiempo.

Cada ronda concede una estrella. La primera persona en sumar cinco gana el duelo. El botón «Reiniciar» y la tecla F2 inician una partida completa.

## Estructura

- `Assets/CyberDuel/Runtime` contiene las reglas del duelo, el controlador de entrada y presentación, y la geometría de las estrellas del marcador.
- `Assets/CyberDuel/Editor/CyberDuelSceneBuilder.cs` compone la arena con mallas primitivas, materiales URP, luces, dos avatares, cámara y un Canvas. La escena guarda las referencias a estos objetos.
- `Assets/CyberDuel/Materials` contiene los materiales persistentes que genera el constructor. La paleta y la geometría se definen en el código de Editor.
- `Assets/CyberDuel/Tests` contiene las pruebas de Play Mode del duelo.

## Reproducir la generación

En el menú de Unity seleccionar **Cyber Duel → Generar DuelArena**. La generación reemplaza el contenido de la escena generada. Mantiene su ruta y la registra en primer lugar en Build Settings. Para ejecutar desde PowerShell, cerrar el editor que tenga abierto el proyecto y situarse en su raíz.

```powershell
$editor = 'D:/UnityHub/Editor/6000.6.4f1/Editor/Unity.exe'
$proyecto = (Get-Location).Path
& $editor -batchmode -nographics -projectPath $proyecto -executeMethod CyberDuel.Editor.CyberDuelSceneBuilder.Build -quit -logFile "$proyecto/Logs/CyberDuel-build.log" | Out-Host
$LASTEXITCODE
```

## Ejecutar las pruebas

```powershell
& $editor -batchmode -nographics -projectPath $proyecto -runTests -testPlatform PlayMode -testFilter CyberDuel.Tests -testResults "$proyecto/Logs/CyberDuel-tests.xml" -logFile "$proyecto/Logs/CyberDuel-tests.log" | Out-Host
$LASTEXITCODE
```

El controlador escucha los eventos de texto del teclado del nuevo Input System. La interfaz usa uGUI y un EventSystem con InputSystemUIInputModule. Las secuencias se comparan en memoria. La ronda alterna entre escritura y resultado, y la victoria detiene el reloj hasta el reinicio.
