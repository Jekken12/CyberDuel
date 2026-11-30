# Inventario de medios V4

## Arte original

El porcentaje corresponde a píxeles con alfa exactamente cero en el PNG de origen. Los cinco fondos RGB son opacos. Las seis fuentes RGBA contienen transparencia real y conservan sus bordes suavizados.

| PNG bajo Assets/Art | Dimensiones | Canales | Transparencia completa | Uso |
|---|---:|---|---:|---|
| Backgrounds/Menu_Background | 1672 × 941 | RGB | 0 % | Portada cinematográfica |
| Backgrounds/WhiteHat_Workstation | 1672 × 941 | RGB | 0 % | Encuadre 1248 × 702 para la estación AEGIS |
| Backgrounds/BlackHat_Workstation | 1672 × 941 | RGB | 0 % | Estación GHOST |
| Wallpapers/Aegis_Wallpaper | 1672 × 941 | RGB | 0 % | Escritorio AEGIS |
| Wallpapers/Ghost_Wallpaper | 1671 × 941 | RGB | 0 % | Escritorio GHOST |
| Branding/Faction_Emblems_AEGIS | 1254 × 1254 | RGBA | 55,08 % | Selección y credencial |
| Branding/Faction_Emblems_GHOST | 1254 × 1254 | RGBA | 60,49 % | Selección y credencial |
| Effects/Interference_Overlay | 1536 × 1024 | RGBA | 51,27 % | Banda de interferencia recortada de la hoja de motivos |
| Sprites/Malware_Sprites | 1536 × 1024 | RGBA | 28,84 % | 40 carpetas, archivos y avisos |
| Sprites/Crypto_Sprites | 1254 × 1254 | RGBA | 63,93 % | 9 módulos reservados para Crypto Lockdown |
| Sprites/Hardware_Sprites | 1254 × 1254 | RGBA | 86,32 % | 9 componentes reservados para operaciones de infraestructura |

La extracción detecta componentes por alfa, los ordena por fila y los recorta individualmente con una franja adicional de cinco píxeles. La distribución de los iconos varía incluso dentro de una misma fila. Cada PNG final mide 192 × 192 y su dibujo ocupa un máximo de 174 × 174. Se inspeccionaron visualmente los 58 recortes y los 51 iconos externos sobre una superficie de escritorio oscura. Los originales se conservan a resolución completa.

## Carga en Unity

| Elemento | Carga o ubicación | Tratamiento |
|---|---|---|
| Fondos, emblemas e interferencia | `Resources.Load<MediaCatalog>("V4Media").Get(nombreDelOriginalSinExtensión)` | Sprites con referencias directas. Texturas sin mipmaps ni copia de CPU. Compresión de alta calidad. Límite 2048 para fondos, 512 para emblemas |
| Derivados de estaciones y efectos | `Assets/CyberDuel/V4/Art` | La estación AEGIS utiliza el encuadre inferior. De la hoja de interferencias se extrae una banda horizontal |
| Archivos internos | `Media/Malware/00` a `39` | Sprites cuadrados transparentes sin compresión destructiva |
| Módulos criptográficos y equipos | `Media/Crypto/00` y `Media/Hardware/00` a `08` | Conservan numeración visual por filas |
| Iconos Lucide | `Media/Icons/<nombre>` | PNG 96 × 96, tintables, transparencia real, sin mipmaps |
| Fuentes TTF | `Media/Fonts/InterUI` y `Media/Fonts/PlexMono` | Recursos Font de Unity para UI Toolkit |
| Fuentes TMP | `Media/Fonts/Inter` y `Media/Fonts/Plex` | Atlas SDF 1024 × 1024 generados a 48 puntos con alfabeto latino, tildes, signos de apertura y puntuación |
| Música instrumental | `Media/Audio/ambient` | Reproducción en streaming con Vorbis |
| Efectos | `Media/Audio/<evento>` | Audio mono con precarga para eventos breves |

### Iconos

Se usa el nombre del SVG oficial sin extensión en la carpeta de recursos. Cada PNG se obtiene del archivo del mismo nombre del directorio `icons` de Lucide 0.468.0. La lista explícita de URLs de entrada se construye en `Tools/art_fetch.py`. [SVG de esta versión](https://github.com/lucide-icons/lucide/tree/0.468.0/icons)

| Función | Nombres |
|---|---|
| Archivos y aplicaciones | folder, folder-open, file-text, file-archive, trash-2, layout-grid, terminal, settings, wrench, book-open, panel-top |
| Identidad y seguridad | webcam, user-round, fingerprint, shield, shield-check, lock-keyhole, key-round, badge-check, scan-line, eye |
| Red y equipos | network, server, monitor, cable, radio, wifi, cpu, hard-drive, activity |
| Ventanas y navegación | minus, x, maximize-2, chevron-left, chevron-right, arrow-left, arrow-right, search, log-out, copy |
| Operaciones y estado | play, power, volume-2, bell, crosshair, triangle-alert, check, circle-help, clock, send, star |

### Audio

| Evento | Archivo del autor | Procedencia y licencia |
|---|---|---|
| click | Audio/click_002.ogg | Kenney Interface Sounds · CC0 |
| key | Audio/tick_001.ogg | Kenney Interface Sounds · CC0 |
| open | Audio/open_002.ogg | Kenney Interface Sounds · CC0 |
| close | Audio/close_001.ogg | Kenney Interface Sounds · CC0 |
| drag | Audio/drop_001.ogg | Kenney Interface Sounds · CC0 |
| notify | Audio/glass_003.ogg | Kenney Interface Sounds · CC0 |
| error | Audio/error_002.ogg | Kenney Interface Sounds · CC0 |
| confirm | Audio/confirmation_002.ogg | Kenney Interface Sounds · CC0 |
| interference | Audio/glitch_002.ogg | Kenney Interface Sounds · CC0 |
| transfer | phaseJump1.mp3 | Kenney Digital Audio · CC0 |
| alert | twoTone2.mp3 | Kenney Digital Audio · CC0 |
| attack | phaserDown2.mp3 | Kenney Digital Audio · CC0 |
| victory | powerUp3.mp3 | Kenney Digital Audio · CC0 |
| defeat | lowDown.mp3 | Kenney Digital Audio · CC0 |
| boot | phaserUp3.mp3 | Kenney Digital Audio · CC0 |
| ambient | ObservingTheStar.ogg | yd · CC0 |

## Reproducir la preparación

Desde la raíz del proyecto con Python 3.10, requests, NumPy, SciPy, Pillow y fontTools:

```powershell
python Tools/art_fetch.py
python Tools/art_prepare.py
python Tools/art_icons.py
```

La descarga guarda el material fuente en `Logs/ArtSources`. La preparación extrae archivos individuales y guarda las hojas de inspección en `Logs`. El menú **Cyber Duel → V4 → Preparar medios** de Unity configura importadores, crea el catálogo, genera las fuentes TMP y comprueba la disponibilidad de los clips y glifos. El constructor de la escena V4 llama al mismo método.
## Modelos fuera del cliente

SFace 2021dec, YuNet 2023mar y MiniFASNet V2/V1SE viven en el volumen de modelos de Docker. La estación usa iconos de Lucide y sonidos de interfaz ya inventariados. [Origen y licencias](BIOMETRICS.md#modelos-y-almacenamiento)
