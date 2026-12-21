#!/usr/bin/env python3
"""Validate the current PowerStones repository layout and runtime package."""
from pathlib import Path
import csv
import re
import subprocess
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MOD = ROOT / "Mod"
SOURCE = MOD / "Source"
TOOLS = MOD / "Tools"
errors = []


def require_file(path: Path) -> None:
    if path.is_file():
        print(f"FILE OK: {path.relative_to(ROOT)}")
    else:
        errors.append(f"MISSING: {path.relative_to(ROOT)}")


# Validate every runtime XML and CSV file.
xml_files = sorted((MOD / "Config").rglob("*.xml"))
if not xml_files:
    errors.append("MISSING: Mod/Config contains no XML files")
for path in xml_files:
    try:
        ET.parse(path)
        print(f"XML OK: {path.relative_to(ROOT)}")
    except (ET.ParseError, OSError) as exc:
        errors.append(f"XML ERROR {path.relative_to(ROOT)}: {exc}")

csv_files = sorted((MOD / "Config").rglob("*.csv"))
localization_keys = set()
if not csv_files:
    errors.append("MISSING: Mod/Config contains no CSV files")
for path in csv_files:
    try:
        with path.open("r", encoding="utf-8-sig", newline="") as handle:
            reader = csv.reader(handle)
            header = next(reader, None)
            if not header:
                raise ValueError("empty file or missing header")
            width = len(header)
            rows = list(reader)
            bad = [number for number, row in enumerate(rows, 2) if len(row) != width]
            if bad:
                raise ValueError(f"expected {width} columns; invalid rows: {bad[:10]}")
            if path.name.lower() == "localization.csv":
                keys = [row[0].strip() for row in rows if row and row[0].strip()]
                duplicates = sorted({key for key in keys if keys.count(key) > 1})
                if duplicates:
                    raise ValueError(f"duplicate localization keys: {duplicates[:10]}")
                localization_keys.update(keys)
        print(f"CSV OK: {path.relative_to(ROOT)} ({width} columns)")
    except Exception as exc:  # noqa: BLE001 - report malformed localization files clearly
        errors.append(f"CSV ERROR {path.relative_to(ROOT)}: {exc}")

# The only current C# project lives under Mod/Source.
required = [
    MOD / "ModInfo.xml",
    MOD / "PowerStones.dll",
    MOD / "UIAtlases" / "ItemIconAtlas" / "powerStoneSmall.png",
    MOD / "UIAtlases" / "ItemIconAtlas" / "powerStoneMedium.png",
    MOD / "UIAtlases" / "ItemIconAtlas" / "powerStoneLarge.png",
    MOD / "UIAtlases" / "ItemIconAtlas" / "powerStonePouch.png",
    MOD / "UIAtlases" / "ItemIconAtlas" / "powerStoneShard.png",
    MOD / "UIAtlases" / "ItemIconAtlas" / "powerStoneUnknown.png",
    SOURCE / "PowerStones.csproj",
    SOURCE / "Commands" / "Commands.cs",
    SOURCE / "Commands" / "PsCommand.cs",
    SOURCE / "Generation" / "StoneBuffPools.cs",
    SOURCE / "Generation" / "StoneConfig.cs",
    SOURCE / "Generation" / "StoneItemFactory.cs",
    SOURCE / "Generation" / "StoneMetadata.cs",
    SOURCE / "Generation" / "StoneRoller.cs",
    SOURCE / "Generation" / "StoneText.cs",
    SOURCE / "Generation" / "StoneTypes.cs",
    SOURCE / "Patches" / "ActionPatches.cs",
    SOURCE / "Patches" / "CombatPatches.cs",
    SOURCE / "Patches" / "Hooks.cs",
    SOURCE / "Patches" / "LootPatches.cs",
    SOURCE / "Patches" / "VisualPatches.cs",
    SOURCE / "Runtime" / "Armor.cs",
    SOURCE / "Runtime" / "Core.cs",
    SOURCE / "Runtime" / "Runtime.cs",
    SOURCE / "Runtime" / "StoneWorkshop.cs",
    SOURCE / "Runtime" / "WorkshopUi.cs",
    MOD / "Config" / "blocks.xml",
    MOD / "Config" / "XUi" / "windows.xml",
    MOD / "Config" / "XUi" / "xui.xml",
    MOD / "Config" / "XUi_InGame" / "windows.xml",
    MOD / "Config" / "XUi_InGame" / "xui.xml",
    SOURCE / "Runtime" / "Totals.cs",
    TOOLS / "gen_buffs.py",
    TOOLS / "Tests" / "Harness.cs",
    TOOLS / "Tests" / "GameStubs.cs",
]
for path in required:
    require_file(path)

if (ROOT / "Source").exists():
    errors.append("STALE SOURCE TREE: root Source/ is a duplicate; use Mod/Source/ only")
else:
    print("SOURCE LAYOUT OK: only Mod/Source/ is present")

# Keep the user-facing mod version and the runtime hook version aligned.
try:
    mod_info = ET.parse(MOD / "ModInfo.xml").getroot()
    version_node = mod_info.find("Version")
    mod_version = version_node.attrib.get("value") if version_node is not None else None
    hooks_text = (SOURCE / "Patches" / "Hooks.cs").read_text(encoding="utf-8-sig")
    match = re.search(r'public\s+const\s+string\s+Version\s*=\s*"([^"]+)"', hooks_text)
    hooks_version = match.group(1) if match else None
    if not mod_version or not hooks_version:
        errors.append("VERSION ERROR: could not read ModInfo.xml Version or Hooks.Version")
    elif mod_version != hooks_version:
        errors.append(f"VERSION MISMATCH: ModInfo.xml={mod_version}, Hooks.Version={hooks_version}")
    else:
        print(f"VERSION OK: {mod_version}")
except (ET.ParseError, OSError) as exc:
    errors.append(f"VERSION ERROR: {exc}")

# Cross-check mod-owned item IDs, localization keys, and custom icons across XML and C#.
try:
    config_roots = [ET.parse(path).getroot() for path in xml_files]
    declared_ids = set()
    for root in config_roots:
        for node in root.iter():
            if node.tag in ("item", "item_modifier", "block"):
                item_id = node.attrib.get("name", "")
                if item_id.startswith("powerStone"):
                    declared_ids.add(item_id)

            # Custom localization keys used by PowerStones must exist in Localization.csv.
            for attribute in ("name_key", "description_key", "tooltip_key", "DescriptionKey"):
                key = node.attrib.get(attribute, "")
                if key.startswith(("powerStone", "buffPowerStone")) and key not in localization_keys:
                    errors.append(f"LOCALIZATION MISSING: {key} (Mod/Config/{node.tag})")

            if node.tag == "property" and node.attrib.get("name") == "CustomIcon":
                icon = node.attrib.get("value", "")
                if icon.startswith("powerStone"):
                    icon_path = MOD / "UIAtlases" / "ItemIconAtlas" / f"{icon}.png"
                    if not icon_path.is_file():
                        errors.append(f"ICON MISSING: {icon_path.relative_to(ROOT)}")

    action_text = (SOURCE / "Patches" / "ActionPatches.cs").read_text(encoding="utf-8-sig")
    action_constants = dict(re.findall(r'const\s+string\s+(\w+)\s*=\s*"([^"]+)"', action_text))
    for constant in ("UnknownItem", "ShardItem", "PouchItem"):
        item_id = action_constants.get(constant)
        if not item_id:
            errors.append(f"ACTION ID ERROR: ActionPatch.{constant} is missing")
        elif item_id not in declared_ids:
            errors.append(f"ITEM ID MISSING: ActionPatch.{constant}={item_id} is not declared in Mod/Config")

    for key in re.findall(r'Localization\.Get\(\s*"([^"]+)"\s*\)', action_text):
        if key.startswith(("powerStone", "buffPowerStone")) and key not in localization_keys:
            errors.append(f"LOCALIZATION MISSING: {key} (Mod/Source/Patches/ActionPatches.cs)")

    for root in config_roots:
        for node in root.iter():
            for attribute in ("name",):
                item_id = node.attrib.get(attribute, "")
                if item_id.startswith("powerStone") and node.tag in ("recipe", "ingredient", "item") and item_id not in declared_ids:
                    errors.append(f"ITEM REFERENCE MISSING: {node.tag} {item_id} is not declared in Mod/Config")
except (ET.ParseError, OSError) as exc:
    errors.append(f"CONFIG CROSS-CHECK ERROR: {exc}")

# The ordered C# stat channel list must match the canonical generator table exactly.
try:
    totals_text = (SOURCE / "Runtime" / "Totals.cs").read_text(encoding="utf-8-sig")
    generator_text = (TOOLS / "gen_buffs.py").read_text(encoding="utf-8-sig")
    all_match = re.search(
        r"public\s+static\s+readonly\s+string\[\]\s+All\s*=\s*\{(.*?)\};",
        totals_text,
        re.DOTALL,
    )
    ch_match = re.search(r"(?m)^CH\s*=\s*\[(.*?)^\]", generator_text, re.DOTALL)
    if not all_match:
        errors.append("CHANNEL ERROR: could not read StatChannels.All from Mod/Source/Runtime/Totals.cs")
    elif not ch_match:
        errors.append("CHANNEL ERROR: could not read CH table from Mod/Tools/gen_buffs.py")
    else:
        csharp_channels = re.findall(r'"([^"\r\n]+)"', all_match.group(1))
        generated_channels = re.findall(r'(?m)^ \("([^"\r\n]+)"', ch_match.group(1))
        if csharp_channels != generated_channels:
            errors.append(
                "CHANNEL MISMATCH: StatChannels.All and gen_buffs.py CH differ\n"
                f"  C#: {csharp_channels}\n  Generator: {generated_channels}"
            )
        else:
            print(f"CHANNELS OK: {len(csharp_channels)} C# channels match generator order")
except OSError as exc:
    errors.append(f"CHANNEL ERROR: {exc}")

# Compare generated buffs.xml with the canonical generator in Mod/Tools.
generator = TOOLS / "gen_buffs.py"
if generator.is_file():
    try:
        result = subprocess.run(
            [sys.executable, str(generator), "--check"],
            cwd=ROOT,
            capture_output=True,
            text=True,
            check=False,
        )
        output = (result.stdout or "").strip()
        if output:
            print(output)
        if result.returncode:
            details = (result.stderr or result.stdout or "generator check failed").strip()
            errors.append(details)
    except OSError as exc:
        errors.append(f"Could not run buffs generator check: {exc}")

# Exercise the release packager without writing dist/PowerStones.zip.
packager = ROOT / "Scripts" / "package_mod.py"
if packager.is_file():
    try:
        result = subprocess.run(
            [sys.executable, str(packager), "--check"],
            cwd=ROOT,
            capture_output=True,
            text=True,
            check=False,
        )
        output = (result.stdout or "").strip()
        if output:
            print(output)
        if result.returncode:
            details = (result.stderr or result.stdout or "release package check failed").strip()
            errors.append(details)
    except OSError as exc:
        errors.append(f"Could not run release package check: {exc}")

if errors:
    print("\nVALIDATION FAILED")
    for error in errors:
        print(f" - {error}")
    sys.exit(1)

print(f"\nVALIDATION PASSED: {len(xml_files)} XML, {len(csv_files)} CSV, current source layout and release package")
