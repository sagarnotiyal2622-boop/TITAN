"""Build the Windows and phone icons from the same TITAN geometry."""
from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[1]
ice, green, graphite = "#effbff", "#61e5bb", "#10191c"
# Coordinates in the 64-unit icon grid. Mirror the facets about the central T.
shapes = [
    (ice, [(14, 19), (50, 19), (46, 25), (35, 25), (35, 44), (32, 49), (29, 44), (29, 25), (18, 25)]),
]
for side in [-1, 1]:
    for row in range(2):
        pts = [(6, 28+row*7), (16-row*2, 26+row*8), (13-row*2, 31+row*8), (6, 33+row*7)]
        shapes.append((green, [(32+side*x, y) for x,y in pts]))

image = Image.new("RGBA", (1024, 1024))
draw = ImageDraw.Draw(image)
draw.ellipse((16,16,1008,1008), fill=graphite)
draw.ellipse((64,64,960,960), outline=green, width=40)
svg = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">',
       f'<circle cx="32" cy="32" r="31" fill="{graphite}"/>',
       f'<circle cx="32" cy="32" r="26.75" fill="none" stroke="{green}" stroke-width="2.5"/>']
for colour, points in shapes:
    draw.polygon([(x*16,y*16) for x,y in points], fill=colour)
    vertices = " ".join(f"{x},{y}" for x,y in points)
    svg.append(f'<polygon points="{vertices}" fill="{colour}"/>')
svg.append("</svg>")
(root/"cloud/app/icon.svg").write_text("\n".join(svg)+"\n", encoding="utf-8", newline="\n")
image.resize((256,256), Image.Resampling.LANCZOS).save(root/"assets/titan.ico", sizes=[(i,i) for i in [16,24,32,48,64,128,256]])
