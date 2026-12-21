#!/usr/bin/env python3
"""Compatibility wrapper for the canonical generator in Mod/Tools/gen_buffs.py."""
from pathlib import Path
import runpy
import sys

ROOT = Path(__file__).resolve().parents[1]
GENERATOR = ROOT / "Mod" / "Tools" / "gen_buffs.py"
if not GENERATOR.is_file():
    raise SystemExit(f"Canonical generator not found: {GENERATOR}")

sys.argv[0] = str(GENERATOR)
runpy.run_path(str(GENERATOR), run_name="__main__")
