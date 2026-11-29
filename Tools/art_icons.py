"""Rasterize the white, two-unit strokes of the project's selected Lucide assets."""
from pathlib import Path
from xml.etree import ElementTree
from PIL import Image, ImageDraw
from fontTools.pens.basePen import BasePen
from fontTools.svgLib.path import parse_path


ROOT = Path(__file__).resolve().parents[1]
RASTER_SCALE = 16
SIZE = 24 * RASTER_SCALE


class Outline(BasePen):
    def __init__(self):
        super().__init__(None)
        self.paths = []

    def _moveTo(self, point):
        self.paths.append([point])

    def _lineTo(self, point):
        self.paths[-1].append(point)

    def curve(self, controls):
        points = [self.paths[-1][-1], *controls]
        for step in range(1, 25):
            t = step / 24
            p = points
            while len(p) > 1:
                p = [tuple(a * (1 - t) + b * t for a, b in zip(start, end)) for start, end in zip(p, p[1:])]
            self._lineTo(p[0])

    def _curveToOne(self, *points):
        self.curve(points)

    def _qCurveToOne(self, *points):
        self.curve(points)

    def _closePath(self):
        self._lineTo(self.paths[-1][0])


def drawing_path(node):
    kind = node.tag.split("}")[-1]
    a = node.attrib
    if kind == "path":
        return a["d"]
    if kind == "line":
        return f"M{a['x1']} {a['y1']} L{a['x2']} {a['y2']}"
    if kind in ("polyline", "polygon"):
        return "M" + a["points"] + (" Z" if kind == "polygon" else "")
    if kind == "circle":
        x, y, r = (float(a[k]) for k in ("cx", "cy", "r"))
        return f"M{x-r} {y} a{r} {r} 0 1 1 {2*r} 0 a{r} {r} 0 1 1 {-2*r} 0 Z"
    if kind == "rect":
        x, y, w, h = (float(a.get(k, 0)) for k in ("x", "y", "width", "height"))
        r = min(float(a.get("rx", 0)), w / 2, h / 2)
        if not r:
            return f"M{x} {y} h{w} v{h} h{-w} Z"
        arc = f"a{r} {r} 0 0 1"
        return (f"M{x+r} {y} h{w-2*r} {arc} {r} {r} v{h-2*r} {arc} {-r} {r} "
                f"h{2*r-w} {arc} {-r} {-r} v{2*r-h} {arc} {r} {-r} Z")
    raise ValueError(kind)


def rasterize(path, destination):
    mask = Image.new("L", (SIZE, SIZE))
    draw = ImageDraw.Draw(mask)
    svg = ElementTree.parse(path).getroot()
    if svg.attrib["viewBox"] != "0 0 24 24":
        raise ValueError(path)
    for node in svg:
        pen = Outline()
        parse_path(drawing_path(node), pen)
        for contour in pen.paths:
            xy = [(round(x*RASTER_SCALE), round(y*RASTER_SCALE)) for x, y in contour]
            if node.get("fill") == "currentColor" and len(xy) > 2:
                draw.polygon(xy, fill=255)
            if len(xy) >= 2:
                draw.line(xy, fill=255, width=2*RASTER_SCALE, joint="curve")
            for x, y in xy:
                draw.ellipse((x-RASTER_SCALE, y-RASTER_SCALE, x+RASTER_SCALE, y+RASTER_SCALE), fill=255)
    asset = Image.new("RGBA", (96, 96), "white")
    asset.putalpha(mask.resize(asset.size, Image.Resampling.LANCZOS))
    asset.save(destination / (path.stem + ".png"), optimize=True)


if __name__ == "__main__":
    folder = ROOT / "Assets/CyberDuel/V4/Resources/Media/Icons"
    folder.mkdir(parents=True, exist_ok=True)
    for icon in sorted((ROOT / "Logs/ArtSources/lucide-0.468.0").glob("*.svg")):
        rasterize(icon, folder)
