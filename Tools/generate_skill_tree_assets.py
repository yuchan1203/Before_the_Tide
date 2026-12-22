import os
import subprocess
import tempfile
from PIL import Image

OUT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "Assets", "04.Image", "Icons"))
SVG_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "icons_svg"))
EDGE_EXE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(SVG_DIR, exist_ok=True)

INK = "#141E2B"
SW = 'stroke="#141E2B" stroke-width="3.2" stroke-linejoin="round" stroke-linecap="round"'

# 1. Additional skill-tree specific icons (64x64 viewBox -> 128x128 PNG)
SKILL_ICONS = {
    "icon_core_seed": f'''
        <path d="M12 52 Q20 34 32 32 Q44 34 52 52 Z" fill="#E9D5A8" {SW}/>
        <path d="M32 34 L32 18" stroke="#4CAF50" stroke-width="4.5" stroke-linecap="round"/>
        <path d="M32 24 C22 22 18 14 24 10 C30 8 34 16 32 24 Z" fill="#66BB6A" {SW}/>
        <path d="M32 22 C42 20 46 12 40 9 C34 7 31 14 32 22 Z" fill="#4CAF50" {SW}/>
    ''',
    "icon_hands": f'''
        <path d="M18 36 L18 20 C18 17 22 17 22 20 L22 28 L24 28 L24 14 C24 11 29 11 29 14 L29 28 L31 28 L31 13 C31 10 36 10 36 13 L36 28 L38 28 L38 17 C38 14 43 14 43 17 L43 38 C43 48 37 54 29 54 C22 54 16 48 16 40 L12 31 C10 28 14 25 16 28 Z" fill="#F6C744" {SW}/>
    ''',
    "icon_hold_dig": f'''
        <path d="M10 46 L22 34 L32 44 L20 56 C15 58 9 52 10 46 Z" fill="#F6C744" {SW}/>
        <line x1="22" y1="42" x2="42" y2="22" stroke="#C88A4B" stroke-width="6.5" stroke-linecap="round"/>
        <line x1="22" y1="42" x2="42" y2="22" stroke="{INK}" stroke-width="2.6" stroke-linecap="round"/>
        <path d="M38 14 A14 14 0 1 1 50 28" fill="none" stroke="#6EDBF0" stroke-width="4.2" stroke-linecap="round"/>
        <polygon points="50,33 56,23 44,24" fill="#6EDBF0"/>
    ''',
    "icon_drag_build": f'''
        <rect x="8" y="34" width="14" height="18" rx="2" fill="#D9B26F" {SW}/>
        <rect x="25" y="34" width="14" height="18" rx="2" fill="#D9B26F" {SW}/>
        <rect x="42" y="34" width="14" height="18" rx="2" fill="#F6C744" {SW}/>
        <path d="M12 20 L50 20 M42 13 L51 20 L42 27" fill="none" stroke="#6EDBF0" stroke-width="4.5" stroke-linecap="round" stroke-linejoin="round"/>
    ''',
    "icon_early_start": f'''
        <path d="M10 46 L54 46" stroke="#E9D5A8" stroke-width="4" stroke-linecap="round"/>
        <path d="M18 44 A14 14 0 0 1 46 44 Z" fill="#F6C744" {SW}/>
        <line x1="32" y1="12" x2="32" y2="21" stroke="#F6C744" stroke-width="4" stroke-linecap="round"/>
        <line x1="14" y1="20" x2="20" y2="26" stroke="#F6C744" stroke-width="4" stroke-linecap="round"/>
        <line x1="50" y1="20" x2="44" y2="26" stroke="#F6C744" stroke-width="4" stroke-linecap="round"/>
    ''',
    "icon_helpers": f'''
        <circle cx="32" cy="21" r="10" fill="#FFE0B2" {SW}/>
        <path d="M20 18 Q32 8 44 18 Z" fill="#F6C744" {SW}/>
        <path d="M15 54 C15 39 22 34 32 34 C42 34 49 39 49 54 Z" fill="#E8483B" {SW}/>
    ''',
    "icon_friends": f'''
        <circle cx="22" cy="24" r="8" fill="#FFE0B2" {SW}/>
        <path d="M10 52 C10 40 15 36 22 36 C29 36 34 40 34 52 Z" fill="#F6C744" {SW}/>
        <circle cx="42" cy="24" r="8" fill="#FFE0B2" {SW}/>
        <path d="M30 52 C30 40 35 36 42 36 C49 36 54 40 54 52 Z" fill="#5BBCC4" {SW}/>
    ''',
    "icon_rumor": f'''
        <path d="M12 16 H52 V40 H30 L18 51 V40 H12 Z" fill="#FFF4DC" {SW}/>
        <polygon points="32,20 35,26 42,27 37,31 38,37 32,34 26,37 27,31 22,27 29,26" fill="#F6C744" stroke="{INK}" stroke-width="2"/>
    ''',
    "icon_equipment": f'''
        <path d="M16 24 L20 52 H44 L48 24 Z" fill="#E8483B" {SW}/>
        <path d="M14 24 H50" stroke="#F6C744" stroke-width="5" stroke-linecap="round"/>
        <path d="M22 24 C22 12 42 12 42 24" fill="none" stroke="#E9D5A8" stroke-width="4" stroke-linecap="round"/>
    ''',
    "icon_shield": f'''
        <path d="M32 8 L52 16 V32 C52 44 43 52 32 56 C21 52 12 44 12 32 V16 Z" fill="#5BBCC4" {SW}/>
        <path d="M32 15 L45 20 V31 C45 40 39 46 32 49 C25 46 19 40 19 31 V20 Z" fill="#2F8FA8"/>
        <path d="M32 22 L32 42 M23 32 L41 32" stroke="#FFF4DC" stroke-width="4.5" stroke-linecap="round"/>
    ''',
    "icon_ebb_clock": f'''
        <circle cx="32" cy="34" r="20" fill="#FFF4DC" {SW}/>
        <rect x="26" y="7" width="12" height="6" rx="2" fill="#F6C744" {SW}/>
        <line x1="32" y1="34" x2="32" y2="21" stroke="#141E2B" stroke-width="4" stroke-linecap="round"/>
        <line x1="32" y1="34" x2="42" y2="39" stroke="#E8483B" stroke-width="3.5" stroke-linecap="round"/>
    ''',
    "icon_wet_sand": f'''
        <path d="M10 52 Q20 30 32 28 Q44 30 54 52 Z" fill="#C8A26E" {SW}/>
        <path d="M32 8 C32 8 22 20 22 27 C22 33 26.5 37 32 37 C37.5 37 42 33 42 27 C42 20 32 8 32 8 Z" fill="#5BBCC4" {SW}/>
    ''',
    "icon_foundation": f'''
        <rect x="10" y="42" width="44" height="12" rx="2" fill="#9AA5AD" {SW}/>
        <rect x="16" y="28" width="32" height="14" rx="2" fill="#D9B26F" {SW}/>
        <path d="M32 24 L32 10 M24 17 L32 9 L40 17" fill="none" stroke="#4CAF50" stroke-width="4.5" stroke-linecap="round" stroke-linejoin="round"/>
    ''',
    "icon_sweep": f'''
        <path d="M18 16 V34 A14 14 0 0 0 46 34 V16 H38 V34 A6 6 0 0 1 26 34 V16 Z" fill="#E8483B" {SW}/>
        <rect x="18" y="14" width="8" height="8" fill="#E9ECEF" {SW}/>
        <rect x="38" y="14" width="8" height="8" fill="#E9ECEF" {SW}/>
    ''',
    "icon_eye": f'''
        <path d="M8 32 Q32 12 56 32 Q32 52 8 32 Z" fill="#FFF4DC" {SW}/>
        <circle cx="32" cy="32" r="10" fill="#2F8FA8" {SW}/>
        <circle cx="32" cy="32" r="4.5" fill="#141E2B"/>
        <circle cx="28" cy="28" r="2.2" fill="#FFFFFF"/>
    ''',
    "icon_lens": f'''
        <circle cx="28" cy="28" r="16" fill="#6EDBF0" {SW}/>
        <circle cx="28" cy="28" r="10" fill="#B5F4FF"/>
        <line x1="40" y1="40" x2="54" y2="54" stroke="#C88A4B" stroke-width="8" stroke-linecap="round"/>
        <line x1="40" y1="40" x2="54" y2="54" stroke="{INK}" stroke-width="3" stroke-linecap="round"/>
    ''',
    "icon_bottle": f'''
        <rect x="26" y="10" width="12" height="10" rx="2" fill="#C88A4B" {SW}/>
        <path d="M24 20 L40 20 L46 30 V52 C46 54 44 56 41 56 H23 C20 56 18 54 18 52 V30 Z" fill="#6EDBF0" {SW}/>
        <rect x="25" y="34" width="14" height="14" rx="2" fill="#FFF4DC" stroke="{INK}" stroke-width="2.2"/>
    ''',
    "icon_wave_breaker": f'''
        <path d="M8 46 Q20 26 30 34 L24 46 Z" fill="#2F8FA8" {SW}/>
        <path d="M56 46 Q44 26 34 34 L40 46 Z" fill="#2F8FA8" {SW}/>
        <path d="M32 8 L26 30 H34 L28 54 L42 26 H34 Z" fill="#F6C744" {SW}/>
    ''',
    "icon_call_wave": f'''
        <polygon points="14,16 36,32 14,48" fill="#4CAF50" {SW}/>
        <polygon points="34,16 56,32 34,48" fill="#66BB6A" {SW}/>
    ''',
}

def render_svg_to_png(svg_str, out_path, width, height):
    html = f"""<!DOCTYPE html>
<html><head><meta charset="utf-8"><style>
html, body {{ margin:0; padding:0; width:{width}px; height:{height}px; background:transparent; overflow:hidden; }}
</style></head><body>{svg_str}</body></html>"""
    with tempfile.TemporaryDirectory() as tmp:
        hp = os.path.join(tmp, "s.html")
        with open(hp, "w", encoding="utf-8") as f:
            f.write(html)
        url = "file:///" + hp.replace("\\", "/")
        cmd = [
            EDGE_EXE, "--headless", "--disable-gpu",
            "--default-background-color=00000000",
            "--force-device-scale-factor=1",
            f"--window-size={width},{height}",
            f"--screenshot={out_path}", url
        ]
        subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

# Render skill icons in one batch sheet
COLS = 5
CELL = 128
names = list(SKILL_ICONS.keys())
ROWS = (len(names) + COLS - 1) // COLS
W, H = COLS * CELL, ROWS * CELL
cells_html = []
for name in names:
    s = f'<svg xmlns="http://www.w3.org/2000/svg" width="{CELL}" height="{CELL}" viewBox="0 0 64 64">{SKILL_ICONS[name]}</svg>'
    with open(os.path.join(SVG_DIR, f"{name}.svg"), "w", encoding="utf-8") as f:
        f.write(s)
    cells_html.append(f'<div class="cell">{s}</div>')

sheet_html = f"""<!DOCTYPE html><html><head><meta charset="utf-8"><style>
html,body{{margin:0;padding:0;width:{W}px;height:{H}px;background:transparent;overflow:hidden;}}
.g{{display:grid;grid-template-columns:repeat({COLS},{CELL}px);grid-template-rows:repeat({ROWS},{CELL}px);}}
.cell{{width:{CELL}px;height:{CELL}px;display:flex;align-items:center;justify-content:center;}}
</style></head><body><div class="g">{''.join(cells_html)}</div></body></html>"""

with tempfile.TemporaryDirectory() as tmp:
    hp = os.path.join(tmp, "sheet.html")
    sp = os.path.join(tmp, "sheet.png")
    with open(hp, "w", encoding="utf-8") as f:
        f.write(sheet_html)
    subprocess.run([
        EDGE_EXE, "--headless", "--disable-gpu",
        "--default-background-color=00000000",
        "--force-device-scale-factor=1",
        f"--window-size={W},{H}", f"--screenshot={sp}",
        "file:///" + hp.replace("\\", "/")
    ], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    sheet = Image.open(sp).convert("RGBA")
    for idx, name in enumerate(names):
        r, c = idx // COLS, idx % COLS
        sheet.crop((c*CELL, r*CELL, (c+1)*CELL, (r+1)*CELL)).save(os.path.join(OUT_DIR, f"{name}.png"))

# 2. Node Frames (128x128) inspired by reference screenshot:
# Beveled octagonal-corner metallic/gold frame with recessed dark navy well & subtle shadow
def make_node_frame_svg(rim_light, rim_dark, corner_main, corner_hi, well_fill, glow=""):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">
      <!-- Soft drop shadow -->
      <polygon points="20,10 108,10 122,24 122,110 108,124 20,124 6,110 6,24" fill="rgba(8,14,24,0.45)"/>
      {glow}
      <!-- Outer dark outline -->
      <polygon points="18,4 110,4 124,18 124,106 110,120 18,120 4,106 4,18" fill="{INK}"/>
      <!-- Main metallic rim -->
      <polygon points="20,8 108,8 120,20 120,104 108,116 20,116 8,104 8,20" fill="{rim_light}"/>
      <!-- Bottom-right rim bevel shadow -->
      <polygon points="120,20 120,104 108,116 20,116 26,108 104,108 112,100 112,26" fill="{rim_dark}"/>
      <!-- 4 Chamfered Corner Brackets -->
      <polygon points="8,20 20,8 36,8 36,20 20,20 20,36 8,36" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="92,8 108,8 120,20 120,36 108,36 108,20 92,20" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="8,88 20,88 20,104 36,104 36,116 20,116 8,104" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="108,88 120,88 120,104 108,116 92,116 92,104 108,104" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <!-- Corner highlights -->
      <polygon points="12,22 22,12 32,12 32,16 16,16 16,32 12,32" fill="{corner_hi}" opacity="0.65"/>
      <polygon points="96,12 106,12 116,22 116,32 112,32 112,16 96,16" fill="{corner_hi}" opacity="0.65"/>
      <!-- Inner dark well border -->
      <rect x="19" y="19" width="90" height="86" rx="4" fill="{INK}"/>
      <!-- Inner recessed well -->
      <rect x="23" y="23" width="82" height="78" rx="3" fill="{well_fill}"/>
      <!-- Inner top subtle shadow -->
      <rect x="23" y="23" width="82" height="8" rx="2" fill="rgba(0,0,0,0.22)"/>
    </svg>'''

frames = {
    "frame_node_completed": make_node_frame_svg("#E8EDF2", "#B5C2CF", "#E6B44C", "#FFE89E", "#21344D"),
    "frame_node_purchasable": make_node_frame_svg("#FFF6DF", "#D8C59B", "#6EDBF0", "#D6FAFF", "#263F5E"),
    "frame_node_locked": make_node_frame_svg("#7B8B9E", "#5A6A7D", "#586678", "#8A99AB", "#1A2535"),
}
for fname, fsvg in frames.items():
    with open(os.path.join(SVG_DIR, f"{fname}.svg"), "w", encoding="utf-8") as f:
        f.write(fsvg)
    render_svg_to_png(fsvg, os.path.join(OUT_DIR, f"{fname}.png"), 128, 128)

# 3. Tooltip 9-slice Frame (128x128, border=24px)
tooltip_svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">
  <polygon points="14,2 114,2 126,14 126,114 114,126 14,126 2,114 2,14" fill="{INK}"/>
  <polygon points="15,5 113,5 123,15 123,113 113,123 15,123 5,113 5,15" fill="#E3D2B4"/>
  <polygon points="123,15 123,113 113,123 15,123 19,117 110,117 117,110 117,19" fill="#B8A280"/>
  <!-- Corner caps -->
  <polygon points="5,15 15,5 22,5 5,22" fill="#FFF4DC"/>
  <polygon points="106,5 113,5 123,15 123,22" fill="#FFF4DC"/>
  <polygon points="5,106 22,123 15,123 5,113" fill="#9E8968"/>
  <polygon points="123,106 123,113 113,123 106,123" fill="#9E8968"/>
  <!-- Inner dark border & navy fill -->
  <rect x="11" y="11" width="106" height="106" rx="2" fill="{INK}"/>
  <rect x="14" y="14" width="100" height="100" rx="1" fill="#253C5C"/>
</svg>'''
with open(os.path.join(SVG_DIR, "frame_tooltip.svg"), "w", encoding="utf-8") as f:
    f.write(tooltip_svg)
render_svg_to_png(tooltip_svg, os.path.join(OUT_DIR, "frame_tooltip.png"), 128, 128)

# 4. Seamless Tiled Slate-Blue Brick Background (256x256, 4 rows of staggered bricks)
brick_rows = []
row_h = 64
for r in range(4):
    y = r * row_h
    offset = 0 if r % 2 == 0 else 64
    for c in range(-1, 3):
        x = c * 128 + offset
        # Slight per-brick shade variation
        shade = "#6685B0" if ((r + c) % 3 == 0) else ("#5E7CA6" if ((r + c) % 2 == 0) else "#5976A0")
        brick_rows.append(f'''
          <rect x="{x+3}" y="{y+3}" width="122" height="58" rx="4" fill="{shade}"/>
          <rect x="{x+5}" y="{y+5}" width="118" height="6" rx="2" fill="#7796C2" opacity="0.55"/>
          <rect x="{x+5}" y="{y+53}" width="118" height="6" rx="2" fill="#466085" opacity="0.55"/>
        ''')

bg_svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">
  <rect width="256" height="256" fill="#4B668C"/>
  {''.join(brick_rows)}
</svg>'''
with open(os.path.join(SVG_DIR, "bg_skill_brick.svg"), "w", encoding="utf-8") as f:
    f.write(bg_svg)
render_svg_to_png(bg_svg, os.path.join(OUT_DIR, "bg_skill_brick.png"), 256, 256)

print(f"Generated {len(names)} skill icons + 3 node frames + tooltip frame + brick bg in {OUT_DIR}")
