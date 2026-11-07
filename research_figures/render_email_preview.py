"""
Renders the EmailJS HTML template with sample data to a static preview file so
we can visually review the design before pasting into EmailJS.
"""
import os, re

ROOT = os.path.dirname(os.path.abspath(__file__))
SRC  = os.path.join("C:/Users/umipi/monsterchef-admin/research_figures/emailjs_template.html")
OUT  = os.path.join(ROOT, "emailjs_template_preview.html")

sample = {
    "to_name":       "Juan Dela Cruz",
    "teacher_name":  "Mr. Reyes",
    "recipe":        "Adobo",
    "recipe_emoji":  "🍗",
    "score":         "92",
    "stars":         "3",
    "stars_visual":  "★★★",
    "errors":        "1",
    "time_minutes":  "4.2",
    "has_note":      "yes",
    "teacher_note":  "Magaling, Juan! Suriin mo lang yung pagsukat ng toyo next time — kaunti pa kasi.",
}

with open(SRC, "r", encoding="utf-8") as f:
    html = f.read()

# Replace {{var}} with sample values.
def sub(m):
    k = m.group(1).strip()
    return sample.get(k, m.group(0))
html = re.sub(r"\{\{\s*([a-zA-Z0-9_]+)\s*\}\}", sub, html)

with open(OUT, "w", encoding="utf-8") as f:
    f.write(html)

print(f"Wrote {OUT}")
