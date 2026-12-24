"""Builds the bundled "call" icon pack from the Lucide SVGs in assets/lucide.

A headless Edge or Chrome draws every icon on one transparent sheet, and ffmpeg cuts it into lossless WebP
masters, the format Macro Deck stores. Ids and timestamps are fixed, so the same input gives the same pack.

Usage: python scripts/build-icon-pack.py --browser <msedge.exe> --output <call.macroDeckIconPack>
Then:  macrodeck-plugin icon-pack add <call.macroDeckIconPack> --key call --source src/FuSan21.TeamsPlugin --force
"""

import argparse
import json
import pathlib
import subprocess
import tempfile
import uuid
import zipfile

SIZE = 256
# Macro Deck draws an icon across the whole button, so the margin has to be part of the image.
MARGIN = 52
LUCIDE_VERSION = "1.96.0"
STAMP = "2026-12-25T00:00:00Z"
NAMESPACE = uuid.uuid5(uuid.NAMESPACE_URL, "https://github.com/FuSan21/Macro-Deck-Teams-Plugin/icon-pack/call")
# White suits dark buttons and is the default; the light scheme needs dark strokes.
ROWS = {"dark": "#ffffff", "light": "#1f2937"}


def render_sheet(browser, svgs, workdir):
    rows = "".join(
        f'<div style="color:{color}">' + "".join(svgs) + "</div>" for color in ROWS.values())
    page = workdir / "sheet.html"
    page.write_text(
        "<!doctype html><style>html,body{margin:0;background:transparent;overflow:hidden}div{display:flex}"
        f"svg{{display:block;flex:none;box-sizing:border-box;width:{SIZE}px;height:{SIZE}px;padding:{MARGIN}px}}</style>" + rows, encoding="utf-8")
    sheet = workdir / "sheet.png"
    subprocess.run(
        [browser, "--headless=new", "--disable-gpu", "--hide-scrollbars", "--force-device-scale-factor=1",
         f"--user-data-dir={workdir / 'profile'}", "--default-background-color=00000000",
         f"--window-size={SIZE * len(svgs)},{SIZE * len(ROWS)}", f"--screenshot={sheet}", page.as_uri()],
        check=True, capture_output=True, timeout=60)
    return sheet


def cut(sheet, column, row, target):
    subprocess.run(
        ["ffmpeg", "-loglevel", "error", "-y", "-i", str(sheet),
         "-vf", f"crop={SIZE}:{SIZE}:{column * SIZE}:{row * SIZE}",
         "-c:v", "libwebp", "-lossless", "1", "-pix_fmt", "bgra", str(target)],
        check=True, timeout=60)
    return target.read_bytes()


def entry(icon_id, name, **extra):
    return {
        "id": str(icon_id), "name": name, "width": SIZE, "height": SIZE, "isAnimated": False,
        "originalFileName": f"{name}.svg", "originalFormat": "Svg", "state": "Ready",
        "availableSizes": [], "createdAt": STAMP, "updatedAt": STAMP, **extra,
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--browser", required=True)
    parser.add_argument("--output", required=True)
    args = parser.parse_args()

    sources = sorted((pathlib.Path(__file__).resolve().parent.parent / "assets" / "lucide").glob("*.svg"))
    icons, files = [], {}
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temp:
        workdir = pathlib.Path(temp)
        sheet = render_sheet(args.browser, [s.read_text(encoding="utf-8") for s in sources], workdir)
        for column, source in enumerate(sources):
            name = source.stem
            images = {scheme: cut(sheet, column, row, workdir / "cut.webp") for row, scheme in enumerate(ROWS)}
            icon_id = uuid.uuid5(NAMESPACE, name)
            files[f"icons/{icon_id}/master.webp"] = images["dark"]
            appearances = []
            for scheme, image in images.items():
                appearance_id = uuid.uuid5(NAMESPACE, f"{name}/{scheme}")
                files[f"icons/{appearance_id}/master.webp"] = image
                appearances.append(entry(appearance_id, name, traits={"colorScheme": scheme}))
            icons.append(entry(icon_id, name, appearances=appearances))

    pack = {
        "id": str(uuid.uuid5(NAMESPACE, "pack")),
        "name": "Microsoft Teams call controls",
        "description": "Lucide icons (ISC license) used by the Microsoft Teams plugin.",
        "author": "Lucide Icons and Contributors",
        "version": LUCIDE_VERSION,
        "isDefault": False, "isReadOnly": False, "sourceType": "User",
        "createdAt": STAMP, "updatedAt": STAMP,
        "icons": icons,
        "ai": {"interaction": False, "generatedContent": False, "generatedAssets": False},
    }
    with zipfile.ZipFile(args.output, "w", zipfile.ZIP_STORED) as archive:
        for path in sorted(files):
            archive.writestr(zipfile.ZipInfo(path, date_time=(2026, 12, 25, 0, 0, 0)), files[path])
        archive.writestr(zipfile.ZipInfo("pack.json", date_time=(2026, 12, 25, 0, 0, 0)), json.dumps(pack, indent=2))
    print(f"Wrote {len(icons)} icons to {args.output}")


if __name__ == "__main__":
    main()
