"""Generates src/QuickBenchmark/Assets/QuickBenchmark.ico (needs Pillow). Same shape as UI/BoltIcon.cs."""
from pathlib import Path
from PIL import Image, ImageDraw

SHAPE = [(19, 1), (5, 18), (14.5, 18), (11.5, 31), (27, 12.5), (17, 12.5)]
S = 1024
image = Image.new("RGBA", (S, S), (120, 70, 0, 0))
draw = ImageDraw.Draw(image)
points = [(x * S / 32, y * S / 32) for x, y in SHAPE]
draw.polygon(points, fill=(255, 200, 30, 255))
draw.line(points + points[:2], fill=(120, 70, 0, 255), width=S // 20, joint="curve")
target = Path(__file__).parent.parent / "src/QuickBenchmark/Assets/QuickBenchmark.ico"
image.save(target, sizes=[(s, s) for s in (16, 20, 24, 32, 48, 64, 128, 256)])
