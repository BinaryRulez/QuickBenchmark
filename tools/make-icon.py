"""Generates src/QuickBenchmark/Assets/QuickBenchmark.ico and server/public/icon.svg from the shape in UI/ArmIcon.cs (needs Pillow)."""
import re
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).parent.parent
SKIN, INK = "#ffd90f", "#4a2c00"
source = (ROOT / "src/QuickBenchmark/UI/ArmIcon.cs").read_text(encoding="utf-8")


def shape(name):
    declaration = re.search(rf"string {name} =(.*?);", source, re.S)[1]
    return "".join(re.findall(r'"(.*?)"', declaration))


def figures(data):
    """Points of each figure of the path, with the curves cut into short lines."""
    tokens, result, i = data.split(), [], 0
    while i < len(tokens):
        command, i = tokens[i], i + 1
        count = {"M": 1, "L": 1, "C": 3, "Z": 0}[command]
        points = [(float(tokens[i + 2 * k]), float(tokens[i + 2 * k + 1])) for k in range(count)]
        i += 2 * count
        if command == "M":
            result.append(points)
        elif command == "L":
            result[-1] += points
        elif command == "C":
            p = [result[-1][-1], *points]
            for n in range(1, 25):
                t = n / 24
                w = ((1 - t) ** 3, 3 * t * (1 - t) ** 2, 3 * t * t * (1 - t), t ** 3)
                result[-1].append(tuple(sum(w[k] * p[k][axis] for k in range(4)) for axis in (0, 1)))
        else:
            result[-1].append(result[-1][0])
    return result


def draw(size):
    s = size * max(4, 512 // size)
    image = Image.new("RGBA", (s, s), (74, 44, 0, 0))
    canvas = ImageDraw.Draw(image)

    def stroke(points, width):
        r = width / 2
        canvas.line(points, fill=INK, width=round(width))
        for x, y in points:
            canvas.ellipse((x - r, y - r, x + r, y + r), fill=INK)

    def scaled(data):
        return [[(x * s / 32, y * s / 32) for x, y in f] for f in figures(data)]

    for f in scaled(shape("Outline")):
        canvas.polygon(f, fill=SKIN)
        stroke(f, max(1 / size, 1.3 / 32) * s)
    if size >= 24:
        for f in scaled(shape("Details")):
            stroke(f, 1.1 / 32 * s)
    return image.resize((size, size), Image.LANCZOS)


pictures = [draw(size) for size in (256, 128, 64, 48, 32, 24, 20, 16)]
pictures[0].save(ROOT / "src/QuickBenchmark/Assets/QuickBenchmark.ico", sizes=[p.size for p in pictures], append_images=pictures[1:])
(ROOT / "server/public/icon.svg").write_text(
    f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 32 32" stroke="{INK}" stroke-linejoin="round" stroke-linecap="round">'
    f'<path d="{shape("Outline")}" fill="{SKIN}" stroke-width="1.3"/>'
    f'<path d="{shape("Details")}" fill="none" stroke-width="1.1"/></svg>\n')
