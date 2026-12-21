#!/usr/bin/env python3
"""Build or validate a clean player release ZIP from runtime files only."""
from pathlib import Path, PurePosixPath
import argparse
import io
import zipfile
from typing import List, Union

ROOT = Path(__file__).resolve().parents[1]
MOD = ROOT / "Mod"
DIST = ROOT / "dist"
OUT = DIST / "PowerStones.zip"
RUNTIME_FILES = ("ModInfo.xml", "PowerStones.dll")
REQUIRED_RUNTIME_FILES = (
    "Config/items.xml",
    "Config/item_modifiers.xml",
    "Config/buffs.xml",
    "Config/loot.xml",
    "Config/recipes.xml",
    "Config/Localization.csv",
    "UIAtlases/ItemIconAtlas/powerStoneSmall.png",
    "UIAtlases/ItemIconAtlas/powerStoneMedium.png",
    "UIAtlases/ItemIconAtlas/powerStoneLarge.png",
    "UIAtlases/ItemIconAtlas/powerStoneUnknown.png",
    "UIAtlases/ItemIconAtlas/powerStoneShard.png",
    "UIAtlases/ItemIconAtlas/powerStonePouch.png",
)
RUNTIME_DIRS = ("Config", "UIAtlases")


def collect_runtime_files() -> List[Path]:
    required = [MOD / name for name in RUNTIME_FILES + REQUIRED_RUNTIME_FILES]
    missing = [path for path in required if not path.exists()]
    if missing:
        labels = ", ".join(str(path.relative_to(ROOT)) for path in missing)
        raise SystemExit(f"Missing release content: {labels}")

    files = [MOD / name for name in RUNTIME_FILES]
    for dirname in RUNTIME_DIRS:
        folder = MOD / dirname
        if folder.is_dir():
            files.extend(path for path in folder.rglob("*") if path.is_file())

    # Keep order stable and never allow developer files to leak into the release.
    result = sorted(set(files), key=lambda path: path.relative_to(MOD).as_posix().lower())
    for path in result:
        relative = path.relative_to(MOD).as_posix()
        if relative.startswith("Source/") or relative.startswith("Tools/"):
            raise SystemExit(f"Developer file must not be packaged: {relative}")
        if relative.endswith((".cs", ".csproj", ".pdb")) or relative == "README.md":
            raise SystemExit(f"Non-runtime file must not be packaged: {relative}")
    return result


def write_archive(files: List[Path], destination: Union[Path, io.BytesIO]) -> None:
    with zipfile.ZipFile(destination, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for path in files:
            relative = PurePosixPath("PowerStones") / PurePosixPath(path.relative_to(MOD).as_posix())
            archive.write(path, relative.as_posix())


def validate_archive(files: List[Path]) -> None:
    buffer = io.BytesIO()
    write_archive(files, buffer)
    with zipfile.ZipFile(buffer, "r") as archive:
        names = archive.namelist()
        if not names:
            raise SystemExit("Release package is empty")
        bad = [name for name in names if "/Source/" in name or "/Tools/" in name or name.endswith((".cs", ".csproj", ".pdb"))]
        if bad:
            raise SystemExit("Developer files found in release package: " + ", ".join(bad[:10]))
        required_names = {f"PowerStones/{name}" for name in RUNTIME_FILES}
        missing = sorted(required_names.difference(names))
        if missing:
            raise SystemExit("Release package is missing: " + ", ".join(missing))
    print(f"PACKAGE CHECK PASSED: {len(files)} runtime files; source, tools and documentation excluded")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="validate package contents without writing ZIP")
    args = parser.parse_args()

    files = collect_runtime_files()
    if args.check:
        validate_archive(files)
        return

    DIST.mkdir(exist_ok=True)
    write_archive(files, OUT)
    print(f"Created {OUT.relative_to(ROOT)} ({len(files)} runtime files)")


if __name__ == "__main__":
    main()
