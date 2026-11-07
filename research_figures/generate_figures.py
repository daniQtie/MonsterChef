"""
Generates 6 research figures for the Monster Chef thesis, matching the visual style of
the example screenshots (rounded pill nodes, diamond decisions, two-actor data flow,
use-case ovals, schema tables with PK/FK, GANTT bars).

Output: PNG files in the same folder. Embedded later into a .docx via Node/docx.
"""

from PIL import Image, ImageDraw, ImageFont
import os

OUT = os.path.dirname(os.path.abspath(__file__))

# ── Palette / sizes ───────────────────────────────────────────────
BG     = (255, 255, 255)
BLACK  = (0, 0, 0)
TXT    = (40, 40, 40)
GRAY   = (100, 100, 100)
LINE   = (60, 60, 60)
SHADE  = (245, 245, 245)
BLUE   = (66, 133, 244)
GREEN  = (52, 168, 83)
GREEN_BAR = (124, 184, 82)
TBL_BLUE  = (33, 87, 156)
TBL_GREEN = (35, 144, 81)
LIGHT_BLUE = (220, 232, 246)
LIGHT_GREEN = (216, 236, 222)

def fnt(size=18, bold=False):
    candidates = ["arialbd.ttf" if bold else "arial.ttf",
                  "Arial Bold.ttf" if bold else "Arial.ttf",
                  "DejaVuSans-Bold.ttf" if bold else "DejaVuSans.ttf"]
    for c in candidates:
        try: return ImageFont.truetype(c, size)
        except Exception: pass
    return ImageFont.load_default()

def text_size(draw, text, font):
    bbox = draw.textbbox((0, 0), text, font=font)
    return bbox[2] - bbox[0], bbox[3] - bbox[1]

def pill(draw, cx, cy, text, font, pad_x=22, pad_y=10, fill=SHADE, outline=LINE):
    """Rounded pill (capsule) like in the example flowchart."""
    w, h = text_size(draw, text, font)
    bw, bh = w + pad_x*2, h + pad_y*2
    x0, y0 = cx - bw//2, cy - bh//2
    x1, y1 = x0 + bw, y0 + bh
    r = bh // 2
    draw.rounded_rectangle((x0, y0, x1, y1), radius=r, fill=fill, outline=outline, width=2)
    draw.text((cx - w//2, cy - h//2 - 2), text, fill=TXT, font=font)
    return (x0, y0, x1, y1)

def rectbox(draw, cx, cy, text, font, pad_x=16, pad_y=10, fill=BG, outline=LINE, lines=None):
    if lines is None: lines = [text]
    widths = [text_size(draw, l, font)[0] for l in lines]
    line_h = text_size(draw, "Ag", font)[1] + 4
    w = max(widths)
    bw = w + pad_x*2
    bh = line_h*len(lines) + pad_y*2
    x0, y0 = cx - bw//2, cy - bh//2
    x1, y1 = x0 + bw, y0 + bh
    draw.rectangle((x0, y0, x1, y1), fill=fill, outline=outline, width=2)
    ty = y0 + pad_y
    for l, lw in zip(lines, widths):
        draw.text((cx - lw//2, ty), l, fill=TXT, font=font)
        ty += line_h
    return (x0, y0, x1, y1)

def diamond(draw, cx, cy, text, font, pad_x=24, pad_y=12, fill=BG, outline=LINE):
    lines = text.split("\n")
    widths = [text_size(draw, l, font)[0] for l in lines]
    line_h = text_size(draw, "Ag", font)[1] + 4
    w = max(widths) + pad_x*2
    h = line_h*len(lines) + pad_y*2 + 10
    pts = [(cx, cy - h//2), (cx + w//2, cy), (cx, cy + h//2), (cx - w//2, cy)]
    draw.polygon(pts, fill=fill, outline=outline)
    # Pillow polygon doesn't accept width; redraw outline with width
    for i in range(len(pts)):
        a, b = pts[i], pts[(i+1) % len(pts)]
        draw.line([a, b], fill=outline, width=2)
    ty = cy - (line_h*len(lines))//2
    for l, lw in zip(lines, widths):
        draw.text((cx - lw//2, ty), l, fill=TXT, font=font)
        ty += line_h
    return (cx, cy, w, h)  # center + size

def arrow(draw, x1, y1, x2, y2, color=LINE, width=2, head=10, label=None, font=None, label_offset=(8,-12)):
    draw.line((x1, y1, x2, y2), fill=color, width=width)
    # arrow head
    import math
    ang = math.atan2(y2 - y1, x2 - x1)
    hx1 = x2 - head*math.cos(ang - math.pi/7)
    hy1 = y2 - head*math.sin(ang - math.pi/7)
    hx2 = x2 - head*math.cos(ang + math.pi/7)
    hy2 = y2 - head*math.sin(ang + math.pi/7)
    draw.polygon([(x2, y2), (hx1, hy1), (hx2, hy2)], fill=color)
    if label and font is not None:
        mx, my = (x1+x2)//2 + label_offset[0], (y1+y2)//2 + label_offset[1]
        draw.text((mx, my), label, fill=TXT, font=font)

def ellipse_uc(draw, cx, cy, text, font, pad_x=18, pad_y=10, fill=BG, outline=LINE):
    w, h = text_size(draw, text, font)
    bw, bh = w + pad_x*2, h + pad_y*2
    draw.ellipse((cx - bw//2, cy - bh//2, cx + bw//2, cy + bh//2), fill=fill, outline=outline, width=2)
    draw.text((cx - w//2, cy - h//2 - 2), text, fill=TXT, font=font)
    return (cx - bw//2, cy - bh//2, cx + bw//2, cy + bh//2)

def actor_label(draw, cx, cy, text, font):
    # Tiny stick figure + label below (use-case style)
    r = 10
    draw.ellipse((cx-r, cy-30, cx+r, cy-10), outline=LINE, width=2)
    draw.line((cx, cy-10, cx, cy+10), fill=LINE, width=2)
    draw.line((cx-12, cy-2, cx+12, cy-2), fill=LINE, width=2)
    draw.line((cx, cy+10, cx-10, cy+25), fill=LINE, width=2)
    draw.line((cx, cy+10, cx+10, cy+25), fill=LINE, width=2)
    w, h = text_size(draw, text, font)
    draw.text((cx - w//2, cy + 30), text, fill=TXT, font=font)


# ════════════════════════════════════════════════════════════════════
# Figure 4 — Data Flow Diagram
# Actors: Student, Teacher (no Admin role in actual code — teacher === admin).
# Two systems on the platform: Admin Web (Next.js) and VR Game (Unity).
# Both read/write Firebase (Firestore + Realtime DB).
# ════════════════════════════════════════════════════════════════════
def fig4_data_flow():
    """Context-style DFD: Student (left) and Teacher (right) interact with the
       Monster Chef System (centre) — which is composed of an Admin Web (Next.js)
       module and a VR Game (Unity) module — both reading/writing Firebase."""
    W, H = 1300, 800
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    f  = fnt(17)
    fb = fnt(19, bold=True)

    d.rectangle((40, 40, W-40, H-40), outline=LINE, width=2)

    # Outer system box (centre)
    sys_x0, sys_y0, sys_x1, sys_y1 = 380, 130, W-380, 470
    d.rectangle((sys_x0, sys_y0, sys_x1, sys_y1), outline=LINE, width=2)
    d.text((sys_x0 + 18, sys_y0 + 10), "Monster Chef System", fill=TXT, font=fb)

    # Inner modules
    web = rectbox(d, (sys_x0 + sys_x1)//2 - 130, (sys_y0 + sys_y1)//2 + 20,
                  "Admin Web\n(Next.js)", fb,
                  lines=["Admin Web", "(Next.js)"], pad_x=22, pad_y=14)
    game = rectbox(d, (sys_x0 + sys_x1)//2 + 130, (sys_y0 + sys_y1)//2 + 20,
                   "VR Game\n(Unity)", fb,
                   lines=["VR Game", "(Unity)"], pad_x=22, pad_y=14)

    # Actors
    stu_cx, stu_cy = 180, 300
    pill(d, stu_cx, stu_cy, "Student", fb, pad_x=26, pad_y=12)
    teach_cx, teach_cy = W-180, 300
    pill(d, teach_cx, teach_cy, "Teacher", fb, pad_x=26, pad_y=12)

    # Firebase (bottom)
    db_cx, db_cy = W//2, 620
    rectbox(d, db_cx, db_cy, "Firebase (Firestore + Realtime DB)", fb,
            lines=["Firebase (Firestore + Realtime DB)"], pad_x=24, pad_y=14)

    # Student <-> System (two arrows, clean)
    arrow(d, stu_cx + 70, stu_cy - 12, sys_x0 - 4, 240, label="Register / Login /\nCook Simulation", font=f, label_offset=(-100, -50))
    arrow(d, sys_x0 - 4, 360, stu_cx + 70, stu_cy + 12, label="Score / Feedback /\nStars", font=f, label_offset=(20, 18))

    # Teacher <-> System
    arrow(d, teach_cx - 70, teach_cy - 12, sys_x1 + 4, 240, label="Approve Students /\nManage Sections", font=f, label_offset=(-200, -50))
    arrow(d, sys_x1 + 4, 360, teach_cx - 70, teach_cy + 12, label="Scores / Live Stream /\nReports", font=f, label_offset=(20, 18))

    # System <-> Firebase
    arrow(d, db_cx - 30, sys_y1 + 4, db_cx - 30, db_cy - 30)
    arrow(d, db_cx + 30, db_cy - 30, db_cx + 30, sys_y1 + 4)
    d.text((db_cx + 60, (sys_y1 + db_cy)//2 - 14), "Read / Write", fill=TXT, font=f)

    img.save(os.path.join(OUT, "fig4_data_flow.png"), "PNG")


# ════════════════════════════════════════════════════════════════════
# Figure 6 — System Flowchart  (pill nodes + diamond decisions; loops)
# ════════════════════════════════════════════════════════════════════
def fig6_flowchart():
    W, H = 1100, 1400
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    f  = fnt(18)
    fs = fnt(15)
    fb = fnt(18, bold=True)

    d.rectangle((40, 40, W-40, H-40), outline=LINE, width=2)

    # Main spine x
    cx = 460

    # Nodes (pills) top-down
    nodes = []
    steps_main = ["Start", "Open Application", "Login / Register", "Select Recipe",
                  "Load 3D Kitchen", "Read Step Instruction"]
    y = 110
    for s in steps_main:
        pill(d, cx, y, s, f, pad_x=24, pad_y=12)
        nodes.append((cx, y))
        y += 90

    # Diamond 1 — Perform Correct Action?
    diamond(d, cx, y + 20, "Correct\nAction?", fb)
    diamond1_y = y + 20
    y += 130

    # YES path — Award Points
    pill(d, cx, y, "Award Points", f, pad_x=24, pad_y=12)
    award_y = y
    y += 90

    # Diamond 2 — Step Finished?
    diamond(d, cx, y + 20, "Step\nFinished?", fb)
    diamond2_y = y + 20
    y += 130

    # NO branch (left) — Show Feedback (X), deduct
    # Drawn from the right side of diamond 1, looping back to "Read Step Instruction"
    feedback_x = cx + 280
    pill(d, feedback_x, diamond1_y, "Show Feedback (X)\n-10 Points", fs, pad_x=20, pad_y=12)

    # NO branch from diamond 2 — back to "Read Step Instruction"
    nostep_x = cx - 320
    pill(d, nostep_x, diamond2_y, "Next Step\nin Recipe", fs, pad_x=20, pad_y=12)

    # YES path from diamond 2 — Display Result -> Save -> End
    pill(d, cx, y, "Display Score & Stars", f, pad_x=24, pad_y=12)
    y += 80
    pill(d, cx, y, "Save Progress (Firebase)", f, pad_x=24, pad_y=12)
    y += 80
    pill(d, cx, y, "End", f, pad_x=28, pad_y=12)

    # Arrows for main spine
    for i in range(len(nodes)-1):
        x1, y1 = nodes[i]
        x2, y2 = nodes[i+1]
        arrow(d, x1, y1 + 24, x2, y2 - 24)
    # last main node -> diamond1
    arrow(d, nodes[-1][0], nodes[-1][1] + 24, cx, diamond1_y - 50)
    # diamond1 yes -> award
    arrow(d, cx, diamond1_y + 50, cx, award_y - 24, label="yes", font=fs, label_offset=(10, -8))
    # award -> diamond2
    arrow(d, cx, award_y + 24, cx, diamond2_y - 50)
    # diamond2 yes -> display
    arrow(d, cx, diamond2_y + 50, cx, y - 230, label="yes", font=fs, label_offset=(10, -8))
    # display -> save -> end (auto along spine; we drew separately)
    arrow(d, cx, y - 230 + 24, cx, y - 80 - 24)
    arrow(d, cx, y - 80 + 24, cx, y - 24)

    # diamond1 NO -> show feedback
    arrow(d, cx + 70, diamond1_y, feedback_x - 110, diamond1_y, label="no", font=fs, label_offset=(20, -22))
    # feedback loops back to "Read Step Instruction" (5th main node, index 5)
    rsi_x, rsi_y = nodes[5]
    arrow(d, feedback_x, diamond1_y - 35, feedback_x, rsi_y, color=LINE)
    arrow(d, feedback_x, rsi_y, rsi_x + 130, rsi_y)

    # diamond2 NO -> next step pill -> loops back to "Read Step Instruction"
    arrow(d, cx - 70, diamond2_y, nostep_x + 110, diamond2_y, label="no", font=fs, label_offset=(-30, -22))
    arrow(d, nostep_x, diamond2_y - 35, nostep_x, rsi_y, color=LINE)
    arrow(d, nostep_x, rsi_y, rsi_x - 130, rsi_y)

    img.save(os.path.join(OUT, "fig6_flowchart.png"), "PNG")


# ════════════════════════════════════════════════════════════════════
# Figure 7 — Use Case Diagram
# ════════════════════════════════════════════════════════════════════
def fig7_use_case():
    W, H = 1300, 900
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    f  = fnt(17)
    fb = fnt(18, bold=True)

    # System boundary box
    box_x0, box_y0, box_x1, box_y1 = 280, 60, W-280, H-60
    d.rectangle((box_x0, box_y0, box_x1, box_y1), outline=LINE, width=2)
    d.text((box_x0 + 20, box_y0 + 14), "Monster Chef System", fill=TXT, font=fb)

    # Student actor (left)
    actor_label(d, 130, 380, "Student", fb)
    # Teacher actor (right) — covers all admin/management duties too
    actor_label(d, W-130, 380, "Teacher", fb)

    # Use cases — students (web register + game play) — column 1
    student_ucs = [
        ("Register (Web)", 470, 170),
        ("Set Grade & Section", 470, 240),
        ("Wait for Approval", 470, 310),
        ("Login (Game)", 470, 380),
        ("Select Recipe", 470, 450),
        ("Cook Simulation", 470, 520),
        ("Receive Feedback / Score", 470, 590),
        ("View Progress", 470, 660),
    ]
    # Teacher cases — column 2
    teacher_ucs = [
        ("Approve Students", 870, 170),
        ("Manage Sections", 870, 240),
        ("View Section Scores", 870, 310),
        ("Monitor Live Stream", 870, 380),
        ("Review Student Progress", 870, 450),
        ("Generate Reports", 870, 520),
    ]
    for name, x, y in student_ucs + teacher_ucs:
        ellipse_uc(d, x, y, name, f)

    # Connect Student -> all student use cases
    for _, x, y in student_ucs:
        d.line((150, 390, x - 100, y), fill=LINE, width=2)
    # Teacher -> teacher cases
    for _, x, y in teacher_ucs:
        d.line((W-150, 390, x + 100, y), fill=LINE, width=2)

    img.save(os.path.join(OUT, "fig7_use_case.png"), "PNG")


# ════════════════════════════════════════════════════════════════════
# Helpers for table-style schema / instance figures
# ════════════════════════════════════════════════════════════════════
def draw_table(draw, x, y, title, header_color, rows, col_widths, row_h=36, font=None, font_bold=None, header_text_color=(255,255,255)):
    if font is None: font = fnt(16)
    if font_bold is None: font_bold = fnt(16, bold=True)
    total_w = sum(col_widths)
    # Title band
    draw.rectangle((x, y, x + total_w, y + row_h + 10), fill=header_color)
    tw, th = text_size(draw, title, font_bold)
    draw.text((x + 14, y + (row_h + 10 - th)//2 - 2), title, fill=(255,255,255), font=font_bold)
    cy = y + row_h + 10
    # Column headers
    header_row = rows[0]
    cx = x
    for cw, cell in zip(col_widths, header_row):
        draw.rectangle((cx, cy, cx + cw, cy + row_h), fill=SHADE, outline=LINE)
        tw, th = text_size(draw, cell, font_bold)
        draw.text((cx + 10, cy + (row_h - th)//2 - 2), cell, fill=TXT, font=font_bold)
        cx += cw
    cy += row_h
    # Data rows
    for row in rows[1:]:
        cx = x
        for cw, cell in zip(col_widths, row):
            draw.rectangle((cx, cy, cx + cw, cy + row_h), fill=BG, outline=LINE)
            if cell.startswith("PK:"):
                # Green pill PK
                lbl = "PK"
                w_lbl, h_lbl = text_size(draw, lbl, font_bold)
                pad = 8
                rx0 = cx + 10
                rx1 = rx0 + w_lbl + pad*2
                ry0 = cy + (row_h - (h_lbl + 10))//2
                ry1 = ry0 + h_lbl + 10
                draw.rounded_rectangle((rx0, ry0, rx1, ry1), radius=(ry1-ry0)//2, fill=TBL_BLUE)
                draw.text((rx0 + pad, ry0 + 4), lbl, fill=(255,255,255), font=font_bold)
            elif cell.startswith("FK:"):
                lbl = "FK"
                w_lbl, h_lbl = text_size(draw, lbl, font_bold)
                pad = 8
                rx0 = cx + 10
                rx1 = rx0 + w_lbl + pad*2
                ry0 = cy + (row_h - (h_lbl + 10))//2
                ry1 = ry0 + h_lbl + 10
                draw.rounded_rectangle((rx0, ry0, rx1, ry1), radius=(ry1-ry0)//2, fill=TBL_GREEN)
                draw.text((rx0 + pad, ry0 + 4), lbl, fill=(255,255,255), font=font_bold)
            elif cell.startswith("BOOL:"):
                txt = cell.split(":", 1)[1]
                lbl = txt
                w_lbl, h_lbl = text_size(draw, lbl, font_bold)
                pad = 8
                rx0 = cx + 10
                rx1 = rx0 + w_lbl + pad*2
                ry0 = cy + (row_h - (h_lbl + 10))//2
                ry1 = ry0 + h_lbl + 10
                color = GREEN if txt.lower() == "true" else (192, 70, 64)  # red-ish for false
                draw.rounded_rectangle((rx0, ry0, rx1, ry1), radius=(ry1-ry0)//2, fill=color)
                draw.text((rx0 + pad, ry0 + 4), lbl, fill=(255,255,255), font=font_bold)
            else:
                tw, th = text_size(draw, cell, font)
                draw.text((cx + 10, cy + (row_h - th)//2 - 2), cell, fill=TXT, font=font)
            cx += cw
        cy += row_h
    return (x, y, x + total_w, cy)


# ════════════════════════════════════════════════════════════════════
# Figure 8 — Database Schema
# ════════════════════════════════════════════════════════════════════
def fig8_schema():
    """Schema — three collections from src/lib/types.ts:
       USERS (students AND teachers), SECTIONS (classes), SCORES (cooking attempts).
    """
    W, H = 1500, 900
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    f  = fnt(15)
    fb = fnt(15, bold=True)

    d.rectangle((40, 40, W-40, H-40), outline=LINE, width=2)

    # USERS table (left)
    users_rows = [
        ["Field", "Type", "Key"],
        ["uid (doc ID)", "string", "PK:"],
        ["email", "string", ""],
        ["displayName", "string", ""],
        ["role", "string", ""],
        ["gradeLevel", "string", ""],
        ["sectionId", "string", "FK:"],
        ["sectionName", "string", ""],
        ["teacherId", "string", "FK:"],
        ["approved", "boolean", ""],
        ["createdAt", "timestamp", ""],
        ["lastSeen", "timestamp", ""],
        ["photoURL", "string", ""],
    ]
    users_widths = [200, 130, 70]
    box_users = draw_table(d, 70, 170, "USERS", TBL_BLUE, users_rows, users_widths, font=f, font_bold=fb)

    # SECTIONS (middle)
    sections_rows = [
        ["Field", "Type", "Key"],
        ["id (doc ID)", "string", "PK:"],
        ["name", "string", ""],
        ["teacherId", "string", "FK:"],
        ["studentCount", "number", ""],
        ["createdAt", "timestamp", ""],
    ]
    sections_widths = [180, 130, 70]
    box_sections = draw_table(d, 560, 170, "SECTIONS", TBL_GREEN, sections_rows, sections_widths, font=f, font_bold=fb)

    # SCORES (right)
    scores_rows = [
        ["Field", "Type", "Key"],
        ["id (doc ID)", "string", "PK:"],
        ["studentId", "string", "FK:"],
        ["studentName", "string", ""],
        ["sectionId", "string", "FK:"],
        ["sectionName", "string", ""],
        ["teacherId", "string", "FK:"],
        ["recipe", "string", ""],
        ["score", "number", ""],
        ["errors", "number", ""],
        ["timeSeconds", "number", ""],
        ["stars", "number", ""],
        ["completedAt", "timestamp", ""],
    ]
    scores_widths = [200, 130, 70]
    box_scores = draw_table(d, 1010, 170, "SCORES", TBL_GREEN, scores_rows, scores_widths, font=f, font_bold=fb)

    # FK arrows — all routed ABOVE the tables (y < 170) to avoid crossing them.
    top_lane_a = 140  # USERS.uid -> SCORES.studentId  (long horizontal trip)
    top_lane_b = 120  # SECTIONS.id -> USERS.sectionId
    top_lane_c = 100  # SECTIONS.teacherId -> USERS.uid
    tbl_top = 170
    hdr_h = 46

    # USERS.uid (PK, first data row) -> SCORES.studentId (FK, 2nd data row)
    a_src_x = box_users[2] + 4
    a_src_y = tbl_top + hdr_h + 18
    a_tgt_x = box_scores[0] - 4
    a_tgt_y = tbl_top + hdr_h + 36 + 18
    d.line([(a_src_x, a_src_y), (a_src_x + 20, a_src_y), (a_src_x + 20, top_lane_a),
            (a_tgt_x - 20, top_lane_a), (a_tgt_x - 20, a_tgt_y)], fill=LINE, width=2)
    arrow(d, a_tgt_x - 20, a_tgt_y, a_tgt_x, a_tgt_y)

    # SECTIONS.id (PK, first data row) -> USERS.sectionId (FK, 6th data row)
    b_src_x = box_sections[0] - 4
    b_src_y = tbl_top + hdr_h + 18
    b_tgt_x = box_users[2] + 4
    b_tgt_y = tbl_top + hdr_h + 36*5 + 18
    d.line([(b_src_x, b_src_y), (b_src_x - 30, b_src_y), (b_src_x - 30, top_lane_b),
            (b_tgt_x + 60, top_lane_b), (b_tgt_x + 60, b_tgt_y)], fill=LINE, width=2)
    arrow(d, b_tgt_x + 60, b_tgt_y, b_tgt_x, b_tgt_y)

    # SECTIONS.teacherId (FK, 3rd data row) -> USERS.uid (PK, first data row)
    c_src_x = box_sections[0] - 4
    c_src_y = tbl_top + hdr_h + 36*2 + 18
    c_tgt_x = box_users[2] + 4
    c_tgt_y = tbl_top + hdr_h + 18
    d.line([(c_src_x, c_src_y), (c_src_x - 50, c_src_y), (c_src_x - 50, top_lane_c),
            (c_tgt_x + 30, top_lane_c), (c_tgt_x + 30, c_tgt_y)], fill=LINE, width=2)
    arrow(d, c_tgt_x + 30, c_tgt_y, c_tgt_x, c_tgt_y)

    # Legend
    legend_y = H - 120
    d.rounded_rectangle((100, legend_y, 160, legend_y + 32), radius=16, fill=TBL_BLUE)
    d.text((116, legend_y + 6), "PK", fill=(255,255,255), font=fb)
    d.text((180, legend_y + 6), "Primary Key", fill=TXT, font=f)

    d.rounded_rectangle((100, legend_y + 44, 160, legend_y + 76), radius=16, fill=TBL_GREEN)
    d.text((116, legend_y + 50), "FK", fill=(255,255,255), font=fb)
    d.text((180, legend_y + 50), "Foreign Key (Reference)", fill=TXT, font=f)

    d.text((460, legend_y + 6), "1 : N",  fill=TXT, font=fb)
    d.text((520, legend_y + 6), "One-to-Many Relationship",  fill=TXT, font=f)

    img.save(os.path.join(OUT, "fig8_schema.png"), "PNG")


# ════════════════════════════════════════════════════════════════════
# Figure 9 — Database Instance (Sample data)
# ════════════════════════════════════════════════════════════════════
def fig9_instance():
    W, H = 1500, 1050
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    f  = fnt(14)
    fb = fnt(14, bold=True)

    d.rectangle((40, 40, W-40, H-40), outline=LINE, width=2)

    # USERS (Sample Data) — includes one teacher + students with section info
    users_rows = [
        ["uid (doc ID)", "email", "displayName", "role", "sectionName", "approved"],
        ["Z08AXI3opb...", "juan.delacruz@school.com",  "Juan Dela Cruz",  "student", "Grade 11 - Apple", "BOOL:true"],
        ["tcKYIg5DiOR...", "maria.santos@school.com",  "Maria Santos",    "student", "Grade 11 - Apple", "BOOL:true"],
        ["aPb9kLm2xy...", "pedro.bautista@school.com", "Pedro Bautista",  "student", "Grade 12 - Mango", "BOOL:false"],
        ["10jSPa4qW1e...", "mr.reyes@school.com",      "Mr. Reyes",       "teacher", "—",                "BOOL:true"],
    ]
    users_widths = [180, 280, 200, 110, 200, 130]
    box_users = draw_table(d, 70, 90, "USERS (Sample Data)", TBL_BLUE, users_rows, users_widths, font=f, font_bold=fb)

    # SECTIONS (Sample Data)
    sect_rows = [
        ["id (doc ID)", "name",              "teacherId (FK → users.uid)", "studentCount", "createdAt"],
        ["sec01...",    "Grade 11 - Apple",  "10jSPa4qW1e...",             "32",            "Jun 1 2026"],
        ["sec02...",    "Grade 12 - Mango",  "10jSPa4qW1e...",             "28",            "Jun 1 2026"],
    ]
    sect_widths = [180, 250, 280, 150, 200]
    box_sect = draw_table(d, 70, box_users[3] + 30, "SECTIONS (Sample Data)", TBL_GREEN, sect_rows, sect_widths, font=f, font_bold=fb)

    # SCORES (Sample Data)
    scores_rows = [
        ["id (doc ID)", "studentId (FK)", "studentName", "recipe",    "score", "stars", "completedAt"],
        ["scrA1...",    "Z08AXI3opb...", "Juan Dela Cruz","Adobo",     "90",    "3",     "Jun 4 2026"],
        ["scrB2...",    "Z08AXI3opb...", "Juan Dela Cruz","Sinigang",  "70",    "2",     "Jun 5 2026"],
        ["scrC3...",    "tcKYIg5DiOR...", "Maria Santos", "Kaldereta", "85",    "3",     "Jun 5 2026"],
    ]
    scores_widths = [160, 210, 230, 160, 100, 90, 200]
    box_scores = draw_table(d, 70, box_sect[3] + 30, "SCORES (Sample Data)", TBL_GREEN, scores_rows, scores_widths, font=f, font_bold=fb)

    # Legend arrows showing relationships
    leg_y = box_scores[3] + 30
    d.line([(90, leg_y), (150, leg_y)], fill=GREEN, width=3)
    d.polygon([(150, leg_y), (140, leg_y - 6), (140, leg_y + 6)], fill=GREEN)
    d.text((170, leg_y - 8), "scores.studentId   →   users.uid    (Reference, one student : many scores)", fill=TXT, font=f)

    leg_y += 28
    d.line([(90, leg_y), (150, leg_y)], fill=GREEN, width=3)
    d.polygon([(150, leg_y), (140, leg_y - 6), (140, leg_y + 6)], fill=GREEN)
    d.text((170, leg_y - 8), "users.sectionId    →   sections.id   (Reference, every student/teacher belongs to a section)", fill=TXT, font=f)

    leg_y += 28
    d.line([(90, leg_y), (150, leg_y)], fill=BLUE, width=3)
    d.polygon([(150, leg_y), (140, leg_y - 6), (140, leg_y + 6)], fill=BLUE)
    d.text((170, leg_y - 8), "users.role           determines access (student / teacher — admin === teacher in this system)", fill=TXT, font=f)

    img.save(os.path.join(OUT, "fig9_instance.png"), "PNG")


# ════════════════════════════════════════════════════════════════════
# Figure 10 — GANTT Chart
# ════════════════════════════════════════════════════════════════════
def fig10_gantt():
    W, H = 1300, 760
    img = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(img)
    f  = fnt(15)
    fb = fnt(15, bold=True)
    fs = fnt(12)

    d.rectangle((40, 40, W-40, H-40), outline=LINE, width=2)

    tasks = [
        ("Research & Planning",         (0, 1)),   # months 0..1
        ("Requirement Analysis",        (1, 2)),
        ("System Design",               (2, 3)),
        ("Asset Creation",              (3, 5)),
        ("VR Environment Development",  (4, 6)),
        ("Programming & Integration",   (5, 8)),
        ("Database Setup (Firebase)",   (6, 7)),
        ("Testing & Debugging",         (7, 9)),
        ("Documentation",               (8, 10)),
        ("Final Presentation",          (10, 10)),
    ]
    months = ["Jan","Feb","Mar","Apr","May","Jun","Jul","Aug","Sep","Oct","Nov"]
    # Each month = 4 weeks
    label_w = 290
    chart_x0 = 100 + label_w
    chart_x1 = W - 80
    chart_y0 = 100
    chart_w = chart_x1 - chart_x0
    n_months = len(months)
    weeks_per_month = 4
    total_weeks = n_months * weeks_per_month
    week_w = chart_w / total_weeks
    row_h = 36

    # Header band
    d.rectangle((100, chart_y0, chart_x1, chart_y0 + 30), fill=SHADE, outline=LINE)
    d.text((110, chart_y0 + 6), "Task / Weeks", fill=TXT, font=fb)
    # Month labels
    for i, m in enumerate(months):
        mx0 = chart_x0 + i * weeks_per_month * week_w
        mx1 = mx0 + weeks_per_month * week_w
        w_lbl, h_lbl = text_size(d, m, fb)
        d.text(((mx0 + mx1)//2 - w_lbl//2, chart_y0 + 4), m, fill=TXT, font=fb)
    # Week numbers
    week_band_y = chart_y0 + 30
    d.rectangle((100, week_band_y, chart_x1, week_band_y + 22), fill=BG, outline=LINE)
    for i in range(total_weeks):
        wx = chart_x0 + i * week_w
        d.line((wx, week_band_y, wx, week_band_y + 22), fill=(200,200,200), width=1)
        wnum = str((i % weeks_per_month) + 1)
        w_lbl, h_lbl = text_size(d, wnum, fs)
        d.text((wx + week_w//2 - w_lbl//2, week_band_y + 4), wnum, fill=GRAY, font=fs)

    # Task rows
    row_y = week_band_y + 22
    for label, (start_m, end_m) in tasks:
        # row line
        d.line((100, row_y + row_h, chart_x1, row_y + row_h), fill=(220, 220, 220), width=1)
        d.text((110, row_y + 8), label, fill=TXT, font=f)
        # bar — staggered weekly squares like the example
        start_week = start_m * weeks_per_month
        end_week = end_m * weeks_per_month + weeks_per_month  # cover full end month
        end_week = min(end_week, total_weeks)
        # Stair-step rectangles per week
        for i in range(start_week, end_week):
            wx0 = chart_x0 + i * week_w + 2
            wy0 = row_y + 6
            wx1 = chart_x0 + (i+1) * week_w - 2
            wy1 = row_y + row_h - 6
            d.rectangle((wx0, wy0, wx1, wy1), fill=GREEN_BAR, outline=GREEN)
        row_y += row_h

    img.save(os.path.join(OUT, "fig10_gantt.png"), "PNG")


def main():
    fig4_data_flow()
    print("[OK] fig4_data_flow.png")
    fig6_flowchart()
    print("[OK] fig6_flowchart.png")
    fig7_use_case()
    print("[OK] fig7_use_case.png")
    fig8_schema()
    print("[OK] fig8_schema.png")
    fig9_instance()
    print("[OK] fig9_instance.png")
    fig10_gantt()
    print("[OK] fig10_gantt.png")


if __name__ == "__main__":
    main()
