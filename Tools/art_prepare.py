"""Rebuild local derivatives from the original PNGs and licensed download cache."""
from pathlib import Path
import shutil
import zipfile
import numpy as np
from scipy import ndimage
from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[1]
MEDIA = ROOT / "Assets/CyberDuel/V4/Resources/Media"
ART = ROOT / "Assets/Art"
CACHE = ROOT / "Logs/ArtSources"
LICENSES = ROOT / "Docs/AssetLicenses"
SFX = {
    "interface.zip": {
        "click": "Audio/click_002.ogg", "key": "Audio/tick_001.ogg", "open": "Audio/open_002.ogg",
        "close": "Audio/close_001.ogg", "drag": "Audio/drop_001.ogg", "notify": "Audio/glass_003.ogg",
        "error": "Audio/error_002.ogg", "confirm": "Audio/confirmation_002.ogg",
        "interference": "Audio/glitch_002.ogg",
    },
    "digital.zip": {
        "transfer": "phaseJump1.mp3", "alert": "twoTone2.mp3", "attack": "phaserDown2.mp3",
        "victory": "powerUp3.mp3", "defeat": "lowDown.mp3", "boot": "phaserUp3.mp3",
    },
    "ambience.zip": {"ambient": "ObservingTheStar.ogg"},
}


def slice_icons(sheet, rows, columns):
    rgba = np.asarray(Image.open(ART / "Sprites" / (sheet + "_Sprites.png")).convert("RGBA"))
    alpha = rgba[:, :, 3]
    components, _ = ndimage.label(alpha > 55)
    bounds = [box for box in ndimage.find_objects(components)
              if box and min(part.stop - part.start for part in box) > 45]
    if len(bounds) != rows * columns:
        raise ValueError(f"{sheet}: expected {rows * columns} icons, detected {len(bounds)}")
    bounds.sort(key=lambda box: (box[0].start + box[0].stop) / 2)
    destination = MEDIA / sheet
    destination.mkdir(parents=True, exist_ok=True)
    previews = Image.new("RGB", (columns * 104, rows * 115), "#1c2434")
    for row in range(rows):
        row_bounds = sorted(bounds[row * columns:(row + 1) * columns], key=lambda box: box[1].start)
        for column, (y, x) in enumerate(row_bounds):
            index = row * columns + column
            # Retain antialiased fringes adjoining the individual detected silhouette.
            top, left = max(0, y.start - 5), max(0, x.start - 5)
            region = rgba[top:y.stop + 5, left:x.stop + 5].copy()
            core = region[:, :, 3] > 55
            fringe = ndimage.binary_dilation(core, iterations=5)
            region[:, :, 3] = np.where(fringe, region[:, :, 3], 0)
            sprite = Image.fromarray(region)
            sprite.thumbnail((174, 174), Image.Resampling.LANCZOS)
            square = Image.new("RGBA", (192, 192))
            square.alpha_composite(sprite, ((192 - sprite.width) // 2, (192 - sprite.height) // 2))
            square.save(destination / f"{index:02}.png", optimize=True)
            small = square.resize((96, 96), Image.Resampling.LANCZOS)
            previews.paste(small, (column * 104 + 4, row * 115), small)
            ImageDraw.Draw(previews).text((column * 104 + 40, row * 115 + 96), f"{index:02}", fill="white")
    previews.save(ROOT / "Logs" / (sheet + "-slices.jpg"))


def main():
    for sheet, rows, cols in (("Malware", 5, 8), ("Crypto", 3, 3), ("Hardware", 3, 3)):
        slice_icons(sheet, rows, cols)
    # Keep the workstation monitor, keyboard and desk in frame below the embedded crest.
    derived = ROOT / "Assets/CyberDuel/V4/Art"
    derived.mkdir(parents=True, exist_ok=True)
    Image.open(ART / "Backgrounds/WhiteHat_Workstation.png").crop((213, 239, 1461, 941)).save(
        derived / "WhiteHat_Workstation_Framed.png", optimize=True)
    # The supplied effects atlas contains several motifs. Single-band overlay for low-frequency interference.
    Image.open(ART / "Effects/Interference_Overlay.png").crop((0, 0, 508, 253)).save(
        derived / "Interference_Band.png", optimize=True)
    (MEDIA / "Audio").mkdir(parents=True, exist_ok=True)
    (MEDIA / "Fonts").mkdir(exist_ok=True)
    LICENSES.mkdir(parents=True, exist_ok=True)
    for family in ("InterUI", "PlexMono"):
        shutil.copyfile(CACHE / (family + ".ttf"), MEDIA / "Fonts" / (family + ".ttf"))
    for license_name in ("Lucide-0.468.0", "Lucide", "Inter", "Plex"):
        shutil.copyfile(CACHE / "licenses" / (license_name + ".txt"), LICENSES / (license_name + ".txt"))
    for archive, clips in SFX.items():
        with zipfile.ZipFile(CACHE / archive) as source:
            for name, entry in clips.items():
                (MEDIA / "Audio" / (name + Path(entry).suffix)).write_bytes(source.read(entry))
            if archive == "interface.zip":
                (LICENSES / "Kenney-Interface.txt").write_bytes(source.read("License.txt"))
            if archive == "digital.zip":
                (LICENSES / "Kenney-Digital.txt").write_bytes(source.read("readme.txt"))
    write_notices()


def write_notices():
    texts = [
        "PROTOCOLO CERO: CYBER DUEL",
        "Lucide 0.468.0 — https://github.com/lucide-icons/lucide",
        "Inter — https://github.com/rsms/inter",
        "IBM Plex Mono — https://github.com/IBM/plex",
        "Interface Sounds y Digital Audio por Kenney — CC0 1.0 — https://kenney.nl",
        "Observing The Star por yd — CC0 1.0 — https://opengameart.org/content/another-space-background-track",
        "CC0: https://creativecommons.org/publicdomain/zero/1.0/",
    ]
    for notice in sorted(LICENSES.glob("*.txt")):
        texts.append(notice.read_text(encoding="utf-8-sig"))
    notices = ROOT / "Assets/StreamingAssets/CyberDuel-Licenses.txt"
    notices.parent.mkdir(parents=True, exist_ok=True)
    notices.write_text("\n\n".join(texts), encoding="utf-8")


if __name__ == "__main__":
    main()
