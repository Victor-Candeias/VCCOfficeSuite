#!/usr/bin/env python3
"""Prepare the audited VCC_ProEdit source used by VCC Writer.

Unlike the published ProEdit 0.1.0 NuGet packages, the source ProjectReference
contains the unpublished ProEdit.Collaboration.Editor project.
This script pins the external source to an immutable commit for repeatable builds.
"""
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parent.parent
DEST = ROOT / "external" / "VCC_ProEdit"
REPOSITORY = "https://github.com/Victor-Candeias/VCC_ProEdit.git"
COMMIT = "74d4653622900d65bf2caa5ae6da3a15398cf8d3"


def git(*args: str, cwd: Path) -> str:
    result = subprocess.run(
        ["git", *args], cwd=cwd, check=True, text=True,
        stdout=subprocess.PIPE, stderr=subprocess.PIPE,
    )
    return result.stdout.strip()


def main() -> None:
    if DEST.exists():
        if not (DEST / ".git").exists():
            raise SystemExit(f"{DEST} exists without a Git repository; do not replace local files.")
        actual = git("rev-parse", "HEAD", cwd=DEST)
        if actual != COMMIT:
            raise SystemExit(
                f"VCC_ProEdit is at {actual}, expected {COMMIT}. "
                "Commit or move local work before changing the pinned checkout."
            )
    else:
        DEST.parent.mkdir(parents=True, exist_ok=True)
        DEST.mkdir()
        git("init", cwd=DEST)
        git("remote", "add", "origin", REPOSITORY, cwd=DEST)
        git("fetch", "--depth", "1", "origin", COMMIT, cwd=DEST)
        git("checkout", "--detach", COMMIT, cwd=DEST)

    target = DEST / "src" / "ProEdit.Word.Avalonia" / "ProEdit.Word.Avalonia.csproj"
    collab = DEST / "src" / "ProEdit.Collaboration.Editor" / "ProEdit.Collaboration.Editor.csproj"
    if not target.is_file() or not collab.is_file():
        raise SystemExit("Pinned ProEdit checkout is missing required source projects.")
    print(f"PASS VCC_ProEdit pinned source: {COMMIT}")


if __name__ == "__main__":
    main()
