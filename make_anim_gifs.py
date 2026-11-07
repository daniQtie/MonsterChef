# Assemble Blender PNG frame sequences into looping GIFs.
import os, glob
from PIL import Image

BASE = "C:/Users/umipi/MonsterChef/anim_previews/"
actions = {"Chop": 1000//30, "Stir": 1000//30, "Pour": 1000//30}  # ~30fps frame duration ms

for name, dur in actions.items():
    folder = os.path.join(BASE, name)
    files = sorted(glob.glob(os.path.join(folder, "frame_*.png")))
    if not files:
        print(f"[MC] No frames for {name}")
        continue
    frames = [Image.open(f).convert("RGBA") for f in files]
    # Flatten onto a dark background so the GIF isn't transparent-ugly
    bg = Image.new("RGBA", frames[0].size, (24, 18, 14, 255))
    flat = [Image.alpha_composite(bg, fr).convert("P", palette=Image.ADAPTIVE) for fr in frames]
    out = os.path.join(BASE, f"{name}.gif")
    flat[0].save(out, save_all=True, append_images=flat[1:],
                 duration=dur, loop=0, disposal=2)
    print(f"[MC] Wrote {out}  ({len(files)} frames)")

print("[MC] GIFs done.")
