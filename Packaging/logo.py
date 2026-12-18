# Usage : python logo.py <dossier de sortie>  (la piste retenue est « 1-dialogue »)
# Logo Traduxo, nouvelles pistes : dessin à 4096 px puis réduction (bords nets).
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
S = 4096; OUT = sys.argv[1]
V, M, P = (110, 64, 240), (176, 52, 214), (238, 64, 138)
BLACK = "C:/Windows/Fonts/seguibl.ttf"

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))
def gradient():
    n = 2 * S; ramp = Image.new("RGB", (n, 1))
    for i in range(n):
        t = i / (n - 1); ramp.putpixel((i, 0), lerp(V, M, t * 2) if t < .5 else lerp(M, P, (t - .5) * 2))
    return ramp.resize((n, S)).transform((S, S), Image.AFFINE, (1, 1, 0, 0, 1, 0), resample=Image.BILINEAR).convert("RGBA")
G = gradient()
def blank(): return Image.new("RGBA", (S, S), (0, 0, 0, 0))
def mask(fn): m = Image.new("L", (S, S), 0); fn(ImageDraw.Draw(m)); return m
def paint(img, m, color=None):
    layer = G.copy() if color is None else Image.new("RGBA", (S, S), color); layer.putalpha(ImageChops.multiply(layer.getchannel("A"), m)); return Image.alpha_composite(img, layer)
def shadow(img, m, off=70, blur=80, a=80):
    sh = Image.new("RGBA", (S, S), (50, 10, 70, 255)); sh.putalpha(ImageChops.offset(m.filter(ImageFilter.GaussianBlur(blur)), 0, off).point(lambda v: v * a // 255))
    return Image.alpha_composite(img, sh)
def text(t, size, cx, cy, font=BLACK):
    f = ImageFont.truetype(font, size)
    def fn(d):
        l, tp, r, b = d.textbbox((0, 0), t, font=f); d.text((cx - (l + r) / 2, cy - (tp + b) / 2), t, font=f, fill=255)
    return mask(fn)
def u(*v): return [x * S for x in v]

out = {}

# 1 — Boîte de dialogue de RPG : cadre double, « FR » et la flèche ▼ « suite du texte ».
img = blank()
box = mask(lambda d: d.rounded_rectangle(u(.06, .16, .94, .84), radius=int(S * .12), fill=255))
img = shadow(img, box); img = paint(img, box)
inner = mask(lambda d: d.rounded_rectangle(u(.13, .23, .87, .77), radius=int(S * .07), outline=255, width=int(S * .028)))
img = paint(img, inner, (255, 255, 255, 235))
img = paint(img, text("FR", int(S * .30), S * .47, S * .48), (255, 255, 255, 255))
img = paint(img, mask(lambda d: d.polygon(u(.70, .62, .80, .62, .75, .685), fill=255)), (255, 255, 255, 255))
out["1-dialogue"] = img

# 2 — Tuiles : « A » en pixels (texte du jeu) derrière, « é » lisse (français) devant.
img = blank()
back = mask(lambda d: d.rounded_rectangle(u(.38, .05, .95, .62), radius=int(S * .10), fill=255))
img = shadow(img, back, a=55); img = paint(img, back, (241, 236, 255, 255))
A = [".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#"]   # A en 5x7 pixels
px = S * .048; ox, oy = S * .715 - 2.5 * px, S * .30 - 3.5 * px
img = paint(img, mask(lambda d: [d.rectangle((ox + x * px, oy + y * px, ox + (x + 1) * px - 1, oy + (y + 1) * px - 1), fill=255)
                                  for y, row in enumerate(A) for x, c in enumerate(row) if c == "#"]))
front = mask(lambda d: d.rounded_rectangle(u(.05, .38, .62, .95), radius=int(S * .10), fill=255))
img = shadow(img, front, a=100); img = paint(img, front)
img = paint(img, text("é", int(S * .44), S * .335, S * .645), (255, 255, 255, 255))
out["2-tuiles"] = img

# 3 — Cartouche de jeu avec une bulle « FR » sur l'étiquette.
img = blank()
def cart(d):
    d.rounded_rectangle(u(.14, .05, .86, .95), radius=int(S * .07), fill=255)
    d.polygon(u(.70, .05, .86, .05, .86, .21), fill=0)   # coin coupé
    d.rounded_rectangle(u(.14, .05, .70, .30), radius=int(S * .07), fill=255)
    for i in range(5): d.rectangle((S * (.27 + i * .1), S * .84, S * (.27 + i * .1) + S * .045, S * .92), fill=0)   # contacts
c = mask(cart); img = shadow(img, c); img = paint(img, c)
label = mask(lambda d: (d.rounded_rectangle(u(.23, .30, .77, .70), radius=int(S * .09), fill=255), d.polygon(u(.30, .66, .44, .68, .27, .78), fill=255)))
img = paint(img, label, (255, 255, 255, 255))
img = paint(img, text("FR", int(S * .23), S * .50, S * .485))
out["3-cartouche"] = img

# 4 — Manette-bulle : la manette entière est une bulle de dialogue, « é » à la place des boutons.
img = blank()
def pad(d):
    d.rounded_rectangle(u(.04, .22, .96, .66), radius=int(S * .22), fill=255)
    d.ellipse(u(.03, .36, .40, .86), fill=255); d.ellipse(u(.60, .36, .97, .86), fill=255)
    d.polygon(u(.14, .74, .30, .82, .04, .97), fill=255)   # queue de bulle
p = mask(pad); img = shadow(img, p); img = paint(img, p)
img = paint(img, mask(lambda d: (d.rounded_rectangle(u(.15, .405, .37, .475), radius=int(S * .02), fill=255),
                                 d.rounded_rectangle(u(.225, .33, .295, .55), radius=int(S * .02), fill=255))), (255, 255, 255, 255))
img = paint(img, text("é", int(S * .30), S * .70, S * .43), (255, 255, 255, 255))
out["4-manette"] = img

names = {"1-dialogue": "1. Boîte de dialogue", "2-tuiles": "2. Tuiles pixel → é", "3-cartouche": "3. Cartouche FR", "4-manette": "4. Manette-bulle"}
W = 330; sheet = Image.new("RGB", (4 * W + 20, 560), (24, 14, 46)); d = ImageDraw.Draw(sheet)
for i, (k, im) in enumerate(out.items()):
    im = im.resize((1024, 1024), Image.LANCZOS); im.save(f"{OUT}/v2-{k}.png"); x = 10 + i * W
    big = im.resize((290, 290), Image.LANCZOS); sheet.paste(big, (x + 20, 20), big)
    d.rectangle((x + 170, 340, x + 310, 440), fill=(243, 243, 243))
    for j, sz in enumerate([64, 32]):
        s = im.resize((sz, sz), Image.LANCZOS)
        sheet.paste(s, (x + 30 + j * 80, 358 + (64 - sz) // 2), s); sheet.paste(s, (x + 180 + j * 80, 358 + (64 - sz) // 2), s)
    d.text((x + 20, 480), names[k], font=ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 24), fill=(240, 230, 255))
sheet.save(f"{OUT}/planche-v2.png")
