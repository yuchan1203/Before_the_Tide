import os
import subprocess
import tempfile
from PIL import Image

OUT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "Assets", "04.Image", "Icons"))
SVG_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "icons_svg"))
EDGE_EXE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(SVG_DIR, exist_ok=True)

INK = "#1F364D"
SW = 'stroke="#1F364D" stroke-width="3.2" stroke-linejoin="round" stroke-linecap="round"'

ICONS = {
    # Resources
    "icon_sand": f'''
        <path d="M8 50 Q20 22 32 20 Q44 22 56 50 Z" fill="#F2CA6B" {SW}/>
        <path d="M16 50 Q28 30 38 28 Q48 30 56 50 Z" fill="#E3B252" {SW}/>
        <circle cx="24" cy="36" r="2.2" fill="#FFF4DC"/>
        <circle cx="35" cy="40" r="2.2" fill="#FFF4DC"/>
        <circle cx="44" cy="43" r="1.8" fill="#FFF4DC"/>
    ''',
    "icon_water": f'''
        <path d="M32 8 C32 8 14 28 14 40 C14 50 22 56 32 56 C42 56 50 50 50 40 C50 28 32 8 32 8 Z" fill="#5BBCC4" {SW}/>
        <path d="M23 39 C23 45 27 49 32 49" fill="none" stroke="#E8FCFF" stroke-width="4" stroke-linecap="round"/>
        <circle cx="25" cy="31" r="2.5" fill="#E8FCFF"/>
    ''',
    "icon_shell": f'''
        <path d="M12 42 C8 28 18 14 32 14 C46 14 56 28 52 42 L42 50 L22 50 Z" fill="#F6C744" {SW}/>
        <path d="M24 50 L20 55 L44 55 L40 50 Z" fill="#E3A528" {SW}/>
        <line x1="32" y1="16" x2="32" y2="48" {SW}/>
        <line x1="21" y1="21" x2="27" y2="48" {SW}/>
        <line x1="43" y1="21" x2="37" y2="48" {SW}/>
    ''',
    "icon_glass": f'''
        <polygon points="32,7 51,22 45,53 19,53 13,22" fill="#6EDBF0" {SW}/>
        <polygon points="32,7 43,23 32,46 21,23" fill="#B5F4FF" stroke="#1F364D" stroke-width="2.2" stroke-linejoin="round"/>
        <circle cx="24" cy="18" r="2.5" fill="#FFFFFF"/>
    ''',

    # Tools & Buildings
    "icon_dig": f'''
        <line x1="22" y1="42" x2="46" y2="18" stroke="#C88A4B" stroke-width="7" stroke-linecap="round"/>
        <line x1="22" y1="42" x2="46" y2="18" stroke="{INK}" stroke-width="3" stroke-linecap="round"/>
        <path d="M43 13 L53 23 C56 20 56 15 53 12 C50 9 46 10 43 13 Z" fill="#E8483B" {SW}/>
        <path d="M10 46 L22 34 L32 44 L20 56 C15 58 9 52 10 46 Z" fill="#F6C744" {SW}/>
    ''',
    "icon_repair": f'''
        <line x1="18" y1="50" x2="42" y2="26" stroke="#C88A4B" stroke-width="7.5" stroke-linecap="round"/>
        <line x1="18" y1="50" x2="42" y2="26" stroke="{INK}" stroke-width="3" stroke-linecap="round"/>
        <rect x="33" y="10" width="22" height="14" rx="4" transform="rotate(45 44 17)" fill="#4CAF50" {SW}/>
        <circle cx="19" cy="21" r="4" fill="#F6C744" stroke="{INK}" stroke-width="2.4"/>
    ''',
    "icon_mound": f'''
        <path d="M8 52 Q16 26 32 24 Q48 26 56 52 Z" fill="#E9D5A8" {SW}/>
        <line x1="32" y1="24" x2="32" y2="10" {SW}/>
        <polygon points="32,10 46,15 32,20" fill="#E8483B" {SW}/>
    ''',
    "icon_wall": f'''
        <path d="M8 52 L8 22 L18 22 L18 30 L27 30 L27 22 L37 22 L37 30 L46 30 L46 22 L56 22 L56 52 Z" fill="#D9B26F" {SW}/>
        <line x1="8" y1="40" x2="56" y2="40" stroke="{INK}" stroke-width="2.5"/>
        <line x1="24" y1="40" x2="24" y2="52" stroke="{INK}" stroke-width="2.5"/>
        <line x1="40" y1="40" x2="40" y2="52" stroke="{INK}" stroke-width="2.5"/>
    ''',
    "icon_tower": f'''
        <rect x="20" y="24" width="24" height="30" rx="2" fill="#D9B26F" {SW}/>
        <polygon points="16,25 32,7 48,25" fill="#E8483B" {SW}/>
        <rect x="28" y="33" width="8" height="11" rx="4" fill="#1F364D"/>
        <line x1="16" y1="54" x2="48" y2="54" {SW}/>
    ''',
    "icon_sand_gate": f'''
        <rect x="10" y="20" width="44" height="34" rx="3" fill="#E5C072" {SW}/>
        <path d="M22 54 L22 36 A10 10 0 0 1 42 36 L42 54 Z" fill="#6E4B2F" {SW}/>
        <line x1="32" y1="26" x2="32" y2="54" stroke="#F6C744" stroke-width="2.5"/>
        <rect x="12" y="13" width="10" height="8" fill="#E5C072" {SW}/>
        <rect x="42" y="13" width="10" height="8" fill="#E5C072" {SW}/>
    ''',
    "icon_trench": f'''
        <path d="M6 26 L18 26 L24 46 L40 46 L46 26 L58 26 L58 54 L6 54 Z" fill="#9C7B52" {SW}/>
        <path d="M22 38 Q32 34 42 38 L40 46 L24 46 Z" fill="#5BBCC4" stroke="{INK}" stroke-width="2.4"/>
        <path d="M32 10 L32 28 M25 22 L32 29 L39 22" fill="none" stroke="#F6C744" stroke-width="4" stroke-linecap="round" stroke-linejoin="round"/>
    ''',
    "icon_sandbag": f'''
        <rect x="10" y="36" width="22" height="14" rx="7" fill="#D8C9A3" {SW}/>
        <rect x="32" y="36" width="22" height="14" rx="7" fill="#C9B78E" {SW}/>
        <rect x="20" y="23" width="24" height="14" rx="7" fill="#E6D9B8" {SW}/>
        <line x1="28" y1="23" x2="28" y2="37" stroke="{INK}" stroke-width="2.4"/>
        <line x1="36" y1="23" x2="36" y2="37" stroke="{INK}" stroke-width="2.4"/>
    ''',
    "icon_seawall": f'''
        <polygon points="8,54 14,20 50,20 56,54" fill="#9AA5AD" {SW}/>
        <rect x="10" y="14" width="44" height="8" rx="2" fill="#B8C3CA" {SW}/>
        <line x1="12" y1="36" x2="52" y2="36" stroke="{INK}" stroke-width="2.6"/>
        <line x1="32" y1="22" x2="32" y2="36" stroke="{INK}" stroke-width="2.6"/>
        <line x1="22" y1="36" x2="22" y2="54" stroke="{INK}" stroke-width="2.6"/>
        <line x1="42" y1="36" x2="42" y2="54" stroke="{INK}" stroke-width="2.6"/>
    ''',
    "icon_pier": f'''
        <rect x="8" y="24" width="48" height="10" rx="3" fill="#B07A4B" {SW}/>
        <rect x="14" y="34" width="8" height="20" fill="#8C5E3C" {SW}/>
        <rect x="42" y="34" width="8" height="20" fill="#8C5E3C" {SW}/>
        <path d="M6 48 Q16 42 26 48 T46 48 T58 48" fill="none" stroke="#5BBCC4" stroke-width="4.5" stroke-linecap="round"/>
    ''',
    "icon_flag": f'''
        <line x1="18" y1="54" x2="18" y2="10" stroke="{INK}" stroke-width="4.5" stroke-linecap="round"/>
        <path d="M18 12 L52 21 L18 33 Z" fill="#E8483B" {SW}/>
        <circle cx="18" cy="10" r="3.5" fill="#F6C744" stroke="{INK}" stroke-width="2.5"/>
    ''',
    "icon_house": f'''
        <path d="M10 34 C10 18 20 12 32 12 C44 12 54 18 54 34 Z" fill="#E8483B" {SW}/>
        <path d="M22 34 C22 20 26 12 32 12 C38 12 42 20 42 34 Z" fill="#FFF6E4" {SW}/>
        <line x1="32" y1="34" x2="32" y2="54" {SW}/>
        <line x1="20" y1="54" x2="44" y2="54" {SW}/>
    ''',
    "icon_drain": f'''
        <rect x="10" y="14" width="44" height="36" rx="6" fill="#6E7B85" {SW}/>
        <line x1="20" y1="22" x2="20" y2="42" stroke="#5BBCC4" stroke-width="4.5" stroke-linecap="round"/>
        <line x1="32" y1="22" x2="32" y2="42" stroke="#5BBCC4" stroke-width="4.5" stroke-linecap="round"/>
        <line x1="44" y1="22" x2="44" y2="42" stroke="#5BBCC4" stroke-width="4.5" stroke-linecap="round"/>
    ''',
    "icon_shell_decor": f'''
        <polygon points="32,8 39,23 55,25 43,36 46,52 32,44 18,52 21,36 9,25 25,23" fill="#F6C744" {SW}/>
        <circle cx="32" cy="31" r="6" fill="#FFF6E4" stroke="{INK}" stroke-width="2.4"/>
    ''',
    "icon_lighthouse": f'''
        <polygon points="22,54 26,22 38,22 42,54" fill="#FFF6E4" {SW}/>
        <polygon points="24,42 40,42 41,50 23,50" fill="#E8483B"/>
        <polygon points="25,29 39,29 40,36 24,36" fill="#E8483B"/>
        <rect x="24" y="14" width="16" height="9" rx="2" fill="#F6C744" {SW}/>
        <polygon points="22,14 32,6 42,14" fill="#E8483B" {SW}/>
        <line x1="44" y1="18" x2="56" y2="14" stroke="#F6C744" stroke-width="3.5" stroke-linecap="round"/>
        <line x1="44" y1="21" x2="56" y2="24" stroke="#F6C744" stroke-width="3.5" stroke-linecap="round"/>
    ''',
    "icon_wave": f'''
        <path d="M8 44 C12 22 26 14 38 18 C46 21 48 29 41 33 C36 36 31 32 33 27 C27 28 24 36 30 41 C38 47 50 42 56 36 L56 52 L8 52 Z" fill="#2F8FA8" {SW}/>
        <path d="M16 42 C20 28 30 22 39 24" fill="none" stroke="#E8FCFF" stroke-width="3.5" stroke-linecap="round"/>
    ''',

    # UI Utility
    "icon_tree": f'''
        <line x1="32" y1="48" x2="32" y2="18" {SW}/>
        <line x1="32" y1="34" x2="16" y2="24" {SW}/>
        <line x1="32" y1="34" x2="48" y2="24" {SW}/>
        <circle cx="32" cy="48" r="7" fill="#4CAF50" {SW}/>
        <circle cx="32" cy="16" r="7" fill="#F6C744" {SW}/>
        <circle cx="15" cy="24" r="6" fill="#5BBCC4" {SW}/>
        <circle cx="49" cy="24" r="6" fill="#E8483B" {SW}/>
    ''',
    "icon_pause": f'''
        <rect x="16" y="13" width="11" height="38" rx="4" fill="#1F364D"/>
        <rect x="37" y="13" width="11" height="38" rx="4" fill="#1F364D"/>
    ''',
    "icon_settings": f'''
        <circle cx="32" cy="32" r="14" fill="#9AA5AD" {SW}/>
        <circle cx="32" cy="32" r="6" fill="#FFF6E4" {SW}/>
        <rect x="28" y="7" width="8" height="9" rx="2" fill="#9AA5AD" {SW}/>
        <rect x="28" y="48" width="8" height="9" rx="2" fill="#9AA5AD" {SW}/>
        <rect x="7" y="28" width="9" height="8" rx="2" fill="#9AA5AD" {SW}/>
        <rect x="48" y="28" width="9" height="8" rx="2" fill="#9AA5AD" {SW}/>
    ''',
    "icon_bolt": f'''
        <polygon points="36,8 14,35 30,35 26,56 50,27 34,27" fill="#F6C744" {SW}/>
    ''',
}

# Build a single HTML grid (6 columns x 4 rows, each cell 128x128) and capture once with Edge headless!
COLS = 6
CELL = 128
names = list(ICONS.keys())
ROWS = (len(names) + COLS - 1) // COLS
W = COLS * CELL
H = ROWS * CELL

cells_html = []
for name in names:
    svg_str = f'<svg xmlns="http://www.w3.org/2000/svg" width="{CELL}" height="{CELL}" viewBox="0 0 64 64">{ICONS[name]}</svg>'
    with open(os.path.join(SVG_DIR, f"{name}.svg"), "w", encoding="utf-8") as f:
        f.write(svg_str)
    cells_html.append(f'<div class="cell">{svg_str}</div>')

html = f"""<!DOCTYPE html>
<html>
<head>
<meta charset="utf-8">
<style>
  html, body {{
    margin: 0; padding: 0;
    width: {W}px; height: {H}px;
    background: transparent;
    overflow: hidden;
  }}
  .grid {{
    display: grid;
    grid-template-columns: repeat({COLS}, {CELL}px);
    grid-template-rows: repeat({ROWS}, {CELL}px);
    width: {W}px; height: {H}px;
  }}
  .cell {{
    width: {CELL}px; height: {CELL}px;
    display: flex; align-items: center; justify-content: center;
  }}
</style>
</head>
<body>
<div class="grid">{''.join(cells_html)}</div>
</body>
</html>
"""

with tempfile.TemporaryDirectory() as tmp:
    html_path = os.path.join(tmp, "sheet.html")
    sheet_png = os.path.join(tmp, "sheet.png")
    with open(html_path, "w", encoding="utf-8") as f:
        f.write(html)

    url = "file:///" + html_path.replace("\\", "/")
    cmd = [
        EDGE_EXE,
        "--headless",
        "--disable-gpu",
        "--default-background-color=00000000",
        "--force-device-scale-factor=1",
        f"--window-size={W},{H}",
        f"--screenshot={sheet_png}",
        url,
    ]
    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

    sheet = Image.open(sheet_png).convert("RGBA")
    for idx, name in enumerate(names):
        r = idx // COLS
        c = idx % COLS
        box = (c * CELL, r * CELL, (c + 1) * CELL, (r + 1) * CELL)
        icon = sheet.crop(box)
        icon.save(os.path.join(OUT_DIR, f"{name}.png"))

print(f"Generated {len(names)} SVG + PNG icons in {OUT_DIR}")
