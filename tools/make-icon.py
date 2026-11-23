import sys
from PIL import Image, ImageDraw, ImageFont

out = sys.argv[1]
size = 256
image = Image.new("RGBA", (size, size), (0, 0, 0, 0))
draw = ImageDraw.Draw(image)
draw.rounded_rectangle([8, 8, 248, 248], radius=44, fill=(30, 30, 36, 255))
# terminal text lines
for y, width in ((70, 150), (118, 110), (166, 170)):
    draw.rounded_rectangle([40, y, 40 + width, y + 18], radius=9, fill=(110, 110, 125, 255))
# selection underline on the middle line
draw.rectangle([40, 142, 150, 150], fill=(0, 200, 255, 255))
# yellow jump label
draw.rounded_rectangle([118, 30, 228, 108], radius=14, fill=(255, 214, 0, 255))
font = ImageFont.truetype("C:/Windows/Fonts/consolab.ttf", 50)
draw.text((173, 69), "TJy", font=font, fill=(0, 0, 0, 255), anchor="mm")
image.save(out, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (256, 256)])
