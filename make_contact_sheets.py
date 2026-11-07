# Build a key-pose contact sheet per action so the motion reads at a glance.
import os, glob
from PIL import Image, ImageDraw

BASE = "C:/Users/umipi/MonsterChef/anim_previews/"
# Which frames best show each motion's extremes
picks = {
    "Chop": [1, 4, 9, 12, 15],
    "Stir": [1, 15, 30, 45, 60],
    "Pour": [1, 10, 20, 25, 30],
}
BG = (24, 18, 14, 255)
GOLD = (230, 169, 72, 255)

for name, frames in picks.items():
    folder = os.path.join(BASE, name)
    imgs = []
    for fnum in frames:
        path = os.path.join(folder, f"frame_{fnum:04d}.png")
        if os.path.exists(path):
            imgs.append((fnum, Image.open(path).convert("RGBA")))
    if not imgs:
        print(f"[MC] no frames for {name}")
        continue
    w, h = imgs[0][1].size
    pad, label_h = 8, 22
    sheet = Image.new("RGBA", (w*len(imgs) + pad*(len(imgs)+1),
                               h + label_h + pad*2), BG)
    d = ImageDraw.Draw(sheet)
    for i, (fnum, im) in enumerate(imgs):
        x = pad + i*(w+pad)
        flat = Image.alpha_composite(Image.new("RGBA", im.size, BG), im)
        sheet.paste(flat, (x, label_h))
        d.text((x+4, 4), f"{name}  f{fnum}", fill=GOLD)
    out = os.path.join(BASE, f"{name}_sheet.png")
    sheet.convert("RGB").save(out)
    print(f"[MC] Wrote {out}")
print("[MC] Contact sheets done.")
