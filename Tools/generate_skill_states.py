import os
import subprocess
import tempfile

OUT_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "Assets", "04.Image", "Icons"))
SVG_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "icons_svg"))
EDGE_EXE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(SVG_DIR, exist_ok=True)

INK = "#141E2B"

def render_svg(svg_str, name, width, height):
    with open(os.path.join(SVG_DIR, f"{name}.svg"), "w", encoding="utf-8") as f:
        f.write(svg_str)
    html = f"""<!DOCTYPE html><html><head><meta charset="utf-8"><style>
html,body{{margin:0;padding:0;width:{width}px;height:{height}px;background:transparent;overflow:hidden;}}
</style></head><body>{svg_str}</body></html>"""
    with tempfile.TemporaryDirectory() as tmp:
        hp = os.path.join(tmp, "s.html")
        with open(hp, "w", encoding="utf-8") as f:
            f.write(html)
        subprocess.run([
            EDGE_EXE, "--headless", "--disable-gpu",
            "--default-background-color=00000000",
            "--force-device-scale-factor=1",
            f"--window-size={width},{height}",
            f"--screenshot={os.path.join(OUT_DIR, name + '.png')}",
            "file:///" + hp.replace("\\", "/")
        ], check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

def make_node_frame_svg(rim_light, rim_dark, corner_main, corner_hi, well_fill):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 128 128">
      <polygon points="20,10 108,10 122,24 122,110 108,124 20,124 6,110 6,24" fill="rgba(8,14,24,0.45)"/>
      <polygon points="18,4 110,4 124,18 124,106 110,120 18,120 4,106 4,18" fill="{INK}"/>
      <polygon points="20,8 108,8 120,20 120,104 108,116 20,116 8,104 8,20" fill="{rim_light}"/>
      <polygon points="120,20 120,104 108,116 20,116 26,108 104,108 112,100 112,26" fill="{rim_dark}"/>
      <polygon points="8,20 20,8 36,8 36,20 20,20 20,36 8,36" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="92,8 108,8 120,20 120,36 108,36 108,20 92,20" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="8,88 20,88 20,104 36,104 36,116 20,116 8,104" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="108,88 120,88 120,104 108,116 92,116 92,104 108,104" fill="{corner_main}" stroke="{INK}" stroke-width="2.5" stroke-linejoin="round"/>
      <polygon points="12,22 22,12 32,12 32,16 16,16 16,32 12,32" fill="{corner_hi}" opacity="0.65"/>
      <polygon points="96,12 106,12 116,22 116,32 112,32 112,16 96,16" fill="{corner_hi}" opacity="0.65"/>
      <rect x="19" y="19" width="90" height="86" rx="4" fill="{INK}"/>
      <rect x="23" y="23" width="82" height="78" rx="3" fill="{well_fill}"/>
      <rect x="23" y="23" width="82" height="8" rx="2" fill="rgba(0,0,0,0.22)"/>
    </svg>'''

def make_ribbon_svg(fill_main, fill_shadow, border_gold="#E6B44C"):
    return f'''<svg xmlns="http://www.w3.org/2000/svg" width="96" height="64" viewBox="0 0 96 64">
      <!-- Drop shadow -->
      <polygon points="10,4 86,4 86,44 48,63 10,44" fill="rgba(8,14,24,0.42)"/>
      <!-- Dark outline -->
      <polygon points="8,0 88,0 88,42 48,60 8,42" fill="{INK}"/>
      <!-- Gold trim -->
      <polygon points="12,2 84,2 84,39 48,55 12,39" fill="{border_gold}"/>
      <!-- Inner colored ribbon -->
      <polygon points="17,2 79,2 79,36 48,50 17,36" fill="{fill_main}"/>
      <!-- Top tuck shadow under node -->
      <rect x="17" y="2" width="62" height="8" fill="{fill_shadow}" opacity="0.45"/>
    </svg>'''

lock_svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="0 0 64 64">
  <path d="M21 28 V21 C21 13 26 9 32 9 C38 9 43 13 43 21 V28" fill="none" stroke="{INK}" stroke-width="9" stroke-linecap="round"/>
  <path d="M21 28 V21 C21 13 26 9 32 9 C38 9 43 13 43 21 V28" fill="none" stroke="#B6C4D4" stroke-width="4.5" stroke-linecap="round"/>
  <rect x="14" y="26" width="36" height="28" rx="5" fill="#8C9BAE" stroke="{INK}" stroke-width="3.5" stroke-linejoin="round"/>
  <rect x="17" y="29" width="30" height="6" rx="2" fill="#B8C6D6" opacity="0.65"/>
  <circle cx="32" cy="38" r="4" fill="{INK}"/>
  <polygon points="30,39 34,39 35,47 29,47" fill="{INK}"/>
</svg>'''

# 1. Purchasable (Green)
render_svg(make_node_frame_svg("#7CC289", "#559662", "#68B276", "#B6E8BE", "#365C46"), "frame_node_purchasable", 128, 128)
# 2. Unaffordable (Red/Rose)
render_svg(make_node_frame_svg("#CC7A82", "#9A4E56", "#BA666E", "#F0B4BA", "#613137"), "frame_node_unaffordable", 128, 128)
# 3. Locked (Silver/Blue-Grey)
render_svg(make_node_frame_svg("#DCE6F2", "#99A9BC", "#B0C0D4", "#F4F8FC", "#2D394A"), "frame_node_locked", 128, 128)

# Hanging price ribbons
render_svg(make_ribbon_svg("#5FA66E", "#2C5E38"), "ribbon_green", 96, 64)
render_svg(make_ribbon_svg("#B8484D", "#6E2226"), "ribbon_red", 96, 64)

# Padlock icon
render_svg(lock_svg, "icon_lock", 128, 128)

print("Generated 4-state skill tree frames, hanging ribbons, and padlock icon.")
