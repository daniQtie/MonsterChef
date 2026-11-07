import os, glob
from PIL import Image

BASE = "C:/Users/umipi/MonsterChef/anim_previews/"
for name in ["chicken_explode", "garlic_explode"]:
    folder = os.path.join(BASE, name)
    files = sorted(glob.glob(os.path.join(folder, "frame_*.png")))
    if not files:
        print(f"[MC] no frames for {name}"); continue
    frames = [Image.open(f).convert("RGBA") for f in files]
    bg = Image.new("RGBA", frames[0].size, (24, 18, 14, 255))
    # ping-pong so it assembles->explodes->assembles
    seq = frames + frames[::-1]
    flat = [Image.alpha_composite(bg, fr).convert("P", palette=Image.ADAPTIVE) for fr in seq]
    out = os.path.join(BASE, f"{name}.gif")
    flat[0].save(out, save_all=True, append_images=flat[1:], duration=60, loop=0, disposal=2)
    print(f"[MC] Wrote {out} ({len(files)} frames)")

# Also build a key-pose contact sheet (assembled / mid / exploded) for inline view.
from PIL import ImageDraw
GOLD = (230,169,72,255); BGc=(24,18,14,255)
for name in ["chicken_explode", "garlic_explode"]:
    folder = os.path.join(BASE, name)
    picks = [1, 13, 25]
    imgs = []
    for fn in picks:
        p = os.path.join(folder, f"frame_{fn:04d}.png")
        if os.path.exists(p): imgs.append((fn, Image.open(p).convert("RGBA")))
    if not imgs: continue
    w,h = imgs[0][1].size; pad=8; lh=22
    sheet = Image.new("RGBA",(w*len(imgs)+pad*(len(imgs)+1), h+lh+pad*2), BGc)
    d = ImageDraw.Draw(sheet)
    labels = {1:"assembled", 13:"slicing", 25:"sliced apart"}
    for i,(fn,im) in enumerate(imgs):
        x = pad + i*(w+pad)
        flat = Image.alpha_composite(Image.new("RGBA",im.size,BGc), im)
        sheet.paste(flat,(x,lh))
        d.text((x+4,4), labels.get(fn,str(fn)), fill=GOLD)
    sheet.convert("RGB").save(os.path.join(BASE, f"{name}_sheet.png"))
    print(f"[MC] sheet -> {name}_sheet.png")
print("[MC] done")
