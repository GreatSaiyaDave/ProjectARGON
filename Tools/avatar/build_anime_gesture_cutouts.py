#!/usr/bin/env python3
"""Build 2D AnimeCharacters gesture_*.png cutouts from the owner's anime-1123 frame bank.

Uses rembg (image-to-3dlab venv) on peak frames already keyed for 3D DuelistGestureTrack
sources. Places each cutout on a 1024×1024 transparent canvas with feet near the standing-art
ground line. Does not scrape Konami clients — local episode frames only.
"""
from __future__ import annotations

import hashlib
import os
import shutil
import uuid
from pathlib import Path

from PIL import Image
from rembg import remove

ROOT = Path("/home/greatsaiyadave/DMWRLDZUnityProject/ProjectARGON")
OUT = ROOT / "Assets/Resources/WRLDZ/AnimeCharacters"
CACHE = Path("/home/greatsaiyadave/.cache/argon-dk-scratch/anime-1123")
WORK = Path("/tmp/wrldz_anime_gestures_1209")
WORK.mkdir(parents=True, exist_ok=True)

# (catalog ids to write, gesture slot, absolute source frame, note)
JOBS = [
    # victory
    (["kaiba", "kaiba_da"], "victory", CACHE / "candidates/kaiba_e23_670/f024.jpg", "S1E23 670.9 laugh fists"),
    (["yami_yugi", "yami_yugi_da", "yugi_da"], "victory", CACHE / "source/yami_mind_crush/f032.jpg", "S1E1 1185.3 Mind Crush palm"),
    (["pegasus", "pegasus_da"], "victory", CACHE / "candidates/peg_e27_990/f022.jpg", "S1E27 990.6 fists up"),
    (["joey", "joey_da"], "victory", CACHE / "source/joey_fist_pump/f015.jpg", "S1E1 Joey fist pump"),
    (["mai", "mai_da"], "victory", CACHE / "candidates/mai_e12_264/f026.jpg", "S1E12 264.6 fist raise"),
    (["mokuba", "mokuba_da"], "victory", CACHE / "candidates/mokuba_e08_550/f044.jpg", "S1E8 550.8 fists up"),
    (["weevil", "weevil_da"], "victory", CACHE / "candidates/weevil_e05_286/f030.jpg", "S1E5 weevil gloat"),
    (["tea", "tea_da"], "victory", CACHE / "candidates/tea_e25_729/f030.jpg", "S1E25 tea cheer"),
    (["tristan", "tristan_da"], "victory", CACHE / "candidates/tristan_e31_852/f030.jpg", "S1E31 tristan"),
    (["bakura", "bakura_da", "yami_bakura_da"], "victory", CACHE / "candidates/ybakura_e36_383/f030.jpg", "S1E36 Bakura"),
    # attack / summon improvements (replace identical standing duplicates)
    (["yami_yugi", "yami_yugi_da", "yugi_da"], "attack", CACHE / "source/yami_attack_point/f028.jpg", "S1E24 609.25 attack point"),
    (["joey", "joey_da"], "attack", CACHE / "candidates/joey_e21_442/f022.jpg", "S1E21 442.0 wind-up"),
    (["bandit_keith", "bandit_keith_da"], "attack", CACHE / "candidates/keith_e32_452/f040.jpg", "S1E32 452.8 point"),
    (["mako", "mako_da"], "attack", CACHE / "candidates/mako_e07_405/f060.jpg", "S1E7 405.7 unfold point"),
    (["mokuba", "mokuba_da"], "attack", CACHE / "source/mokuba_palm_thrust/f020.jpg", "S1E8 palm thrust"),
    (["pegasus", "pegasus_da"], "attack", CACHE / "candidates/peg_e39_354/f026.jpg", "S1E39 354.3 backhand"),
    (["yami_yugi", "yami_yugi_da", "yugi_da"], "summon", CACHE / "research_duel_motion", "placeholder"),
]

# duel-motion frame for summon (Yugi fist at brow)
DUEL_MOTION = Path("/home/greatsaiyadave/argon-avatar/research/duel-motion/frames/s1e15_1208.png")


def meta_for(png: Path, guid: str | None = None) -> str:
    guid = guid or uuid.uuid4().hex
    return f"""fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 1024
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 1024
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: {guid[:16]}000000000000000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def cutout(src: Path) -> Image.Image:
    raw = src.read_bytes()
    out = remove(raw)
    im = Image.open(__import__("io").BytesIO(out)).convert("RGBA")
    return im


def place_on_canvas(cut: Image.Image, target_h: int = 920) -> Image.Image:
    """Fit cutout height, feet near y=1006 like standing art."""
    bbox = cut.split()[-1].getbbox()
    if not bbox:
        return Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    cropped = cut.crop(bbox)
    w, h = cropped.size
    scale = target_h / float(h)
    nw, nh = max(1, int(w * scale)), max(1, int(h * scale))
    resized = cropped.resize((nw, nh), Image.LANCZOS)
    canvas = Image.new("RGBA", (1024, 1024), (0, 0, 0, 0))
    x = (1024 - nw) // 2
    y = 1006 - nh  # feet on standing ground line
    if y < 8:
        y = 8
    canvas.alpha_composite(resized, (x, y))
    return canvas


def write_gesture(ids: list[str], slot: str, canvas: Image.Image, note: str) -> list[str]:
    written = []
    for cid in ids:
        dest_dir = OUT / cid
        if not dest_dir.is_dir():
            print(f"SKIP missing char dir {cid}")
            continue
        dest = dest_dir / f"gesture_{slot}.png"
        canvas.save(dest, "PNG")
        meta = dest.with_suffix(".png.meta")
        if not meta.exists():
            meta.write_text(meta_for(dest))
        written.append(f"{cid}/gesture_{slot}.png  # {note}")
        print("WROTE", dest, note)
    return written


def nearest_frame(folder: Path, prefer: str) -> Path | None:
    if folder.is_file():
        return folder
    prefer_path = folder / prefer
    if prefer_path.is_file():
        return prefer_path
    files = sorted(folder.glob("f*.jpg")) + sorted(folder.glob("f*.png"))
    if not files:
        return None
    return files[len(files) // 2]


def main():
    log = []
    jobs = [
        (["kaiba", "kaiba_da"], "victory", CACHE / "candidates/kaiba_e23_670/f024.jpg", "S1E23 670.9 laugh fists"),
        (["yami_yugi", "yami_yugi_da", "yugi_da"], "victory", CACHE / "source/yami_mind_crush/f032.jpg", "S1E1 Mind Crush palm"),
        (["pegasus", "pegasus_da"], "victory", CACHE / "candidates/peg_e27_990/f022.jpg", "S1E27 fists up"),
        (["joey", "joey_da"], "victory", nearest_frame(CACHE / "source/joey_fist_pump", "f015.jpg"), "S1E1 fist pump"),
        (["mai", "mai_da"], "victory", CACHE / "candidates/mai_e12_264/f026.jpg", "S1E12 fist raise"),
        (["mokuba", "mokuba_da"], "victory", CACHE / "candidates/mokuba_e08_550/f044.jpg", "S1E8 fists up"),
        (["weevil", "weevil_da"], "victory", nearest_frame(CACHE / "candidates/weevil_e05_286", "f030.jpg"), "S1E5 gloat"),
        (["tea", "tea_da"], "victory", nearest_frame(CACHE / "candidates/tea_e25_729", "f030.jpg"), "S1E25 cheer"),
        (["tristan", "tristan_da"], "victory", nearest_frame(CACHE / "candidates/tristan_e31_852", "f030.jpg"), "S1E31"),
        (["bakura", "bakura_da", "yami_bakura_da"], "victory", nearest_frame(CACHE / "candidates/ybakura_e36_383", "f030.jpg"), "S1E36"),
        (["yami_yugi", "yami_yugi_da", "yugi_da"], "attack", CACHE / "source/yami_attack_point/f028.jpg", "S1E24 attack point"),
        (["joey", "joey_da"], "attack", CACHE / "candidates/joey_e21_442/f022.jpg", "S1E21 wind-up"),
        (["bandit_keith", "bandit_keith_da"], "attack", CACHE / "candidates/keith_e32_452/f040.jpg", "S1E32 point"),
        (["mako", "mako_da"], "attack", CACHE / "candidates/mako_e07_405/f060.jpg", "S1E7 unfold point"),
        (["mokuba", "mokuba_da"], "attack", nearest_frame(CACHE / "source/mokuba_palm_thrust", "f020.jpg"), "S1E8 palm thrust"),
        (["pegasus", "pegasus_da"], "attack", CACHE / "candidates/peg_e39_354/f026.jpg", "S1E39 backhand"),
        (["yami_yugi", "yami_yugi_da", "yugi_da"], "summon", DUEL_MOTION, "S1E15 12:08 fist at brow"),
        (["kaiba", "kaiba_da"], "attack", nearest_frame(CACHE / "source/kaiba_attack_sweep", "f020.jpg"), "Kaiba attack sweep"),
        (["mai", "mai_da"], "attack", CACHE / "candidates/mai_e12_264/f026.jpg", "S1E12 fist raise as attack"),
        (["weevil", "weevil_da"], "attack", nearest_frame(CACHE / "candidates/weevil_e05_245", "f030.jpg"), "S1E5 weevil"),
    ]

    for ids, slot, src, note in jobs:
        if src is None or not Path(src).is_file():
            print("MISSING", ids, slot, src)
            log.append(f"MISSING {ids} {slot} {src}")
            continue
        src = Path(src)
        print("CUT", src)
        cut = cutout(src)
        # waist-up anime frames: use larger fill so the figure reads on the billboard
        canvas = place_on_canvas(cut, target_h=900 if slot == "victory" else 880)
        work_png = WORK / f"{ids[0]}_{slot}.png"
        canvas.save(work_png)
        log.extend(write_gesture(ids, slot, canvas, f"{note} ← {src}"))

    # For remaining character dirs without gesture_victory, copy attack if present else leave idle duplicate
    for d in sorted(OUT.iterdir()):
        if not d.is_dir():
            continue
        vic = d / "gesture_victory.png"
        if vic.exists():
            continue
        atk = d / "gesture_attack.png"
        if atk.exists():
            shutil.copy2(atk, vic)
            meta = vic.with_suffix(".png.meta")
            if not meta.exists():
                meta.write_text(meta_for(vic))
            log.append(f"FALLBACK_COPY {d.name}/gesture_victory.png from attack")
            print("FALLBACK", d.name)

    report = WORK / "REPORT.txt"
    report.write_text("\n".join(log) + "\n")
    print("DONE", report)


if __name__ == "__main__":
    main()
