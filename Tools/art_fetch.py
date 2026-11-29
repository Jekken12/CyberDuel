"""Fetch the individual upstream media used by Cyber Duel into Logs/ArtSources."""
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import requests


ROOT = Path(__file__).resolve().parents[1]
CACHE = ROOT / "Logs/ArtSources"
ICONS = """folder folder-open file-text terminal settings webcam user-round network shield
file-archive lock-keyhole key-round badge-check server wrench triangle-alert trash-2
layout-grid minus x maximize-2 chevron-right arrow-right arrow-left bell power wifi
activity crosshair eye check search play volume-2 fingerprint log-out send shield-check
cpu clock hard-drive book-open copy circle-help cable panel-top monitor scan-line chevron-left radio star""".split()
RAW = "https://raw.githubusercontent.com/"
SOURCES = {
    "licenses/Lucide-0.468.0.txt": RAW + "lucide-icons/lucide/0.468.0/LICENSE",
    "licenses/Lucide.txt": RAW + "lucide-icons/lucide/main/LICENSE",
    "licenses/Inter.txt": RAW + "rsms/inter/master/LICENSE.txt",
    "licenses/Plex.txt": RAW + "IBM/plex/master/LICENSE.txt",
    "InterUI.ttf": RAW + "rsms/inter/master/docs/font-files/InterVariable.ttf",
    "PlexMono.ttf": RAW + "IBM/plex/master/packages/plex-mono/fonts/complete/ttf/IBMPlexMono-Regular.ttf",
    "interface.zip": "https://opengameart.org/sites/default/files/kenney_interfaceSounds.zip",
    "digital.zip": "https://opengameart.org/sites/default/files/Digital_SFX_Set.zip",
    "ambience.zip": "https://opengameart.org/sites/default/files/ObservingTheStar.zip",
}
SOURCES.update({f"lucide-0.468.0/{name}.svg": RAW + f"lucide-icons/lucide/0.468.0/icons/{name}.svg" for name in ICONS})


def download(item):
    relative, url = item
    output = CACHE / relative
    if output.is_file():
        return
    response = requests.get(url, timeout=30)
    response.raise_for_status()
    if relative.endswith(".svg") and b"<svg" not in response.content:
        raise ValueError(url)
    if relative.endswith(".zip") and not response.content.startswith(b"PK"):
        raise ValueError(url)
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_bytes(response.content)
    print(relative, len(response.content))


if __name__ == "__main__":
    with ThreadPoolExecutor(max_workers=5) as executor:
        list(executor.map(download, SOURCES.items()))
