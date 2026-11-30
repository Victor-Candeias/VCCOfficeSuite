#!/usr/bin/env python3
"""Discover built Office plugins and stage DLLs + manifests into a release folder.

The host project has NO references or copy targets for individual plugins.
Use after building the solution: python scripts/stage-office-plugins.py <publish-dir> Release
"""
import json
import shutil
import zipfile
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
if len(sys.argv) != 3:
    raise SystemExit("Usage: stage-office-plugins.py <publish-dir> <Debug|Release>")
destination = Path(sys.argv[1]).resolve() / "Plugins"
configuration = sys.argv[2]
if configuration not in ("Debug", "Release"):
    raise SystemExit("Invalid build configuration")
manifests = sorted((ROOT / "src").glob("*/plugin.json"))
if not manifests:
    raise SystemExit("No plugin manifests in src/")
seen = set()
for manifest_path in manifests:
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    plugin_id = manifest.get("id")
    assembly = manifest.get("assembly")
    if not isinstance(plugin_id, str) or not plugin_id or not plugin_id.replace("-", "").replace("_", "").isalnum():
        raise SystemExit(f"Invalid plugin ID in {manifest_path}")
    if not isinstance(assembly, str) or Path(assembly).name != assembly or not assembly.endswith(".dll"):
        raise SystemExit(f"Invalid DLL name in {manifest_path}")
    if plugin_id.lower() in seen:
        raise SystemExit(f"Duplicate plugin ID: {plugin_id}")
    seen.add(plugin_id.lower())
    binary = manifest_path.parent / "bin" / configuration / "net10.0" / assembly
    if not binary.is_file():
        raise SystemExit(f"Plugin not compiled: {binary}")
    # Preserve the existing Plugins/Writer release layout on case-sensitive systems.
    output = destination / (plugin_id[0].upper() + plugin_id[1:])
    output.mkdir(parents=True, exist_ok=True)
    shutil.copy2(manifest_path, output / "plugin.json")
    shutil.copy2(binary, output / assembly)
    # AssemblyDependencyResolver requires the plugin deps manifest for package libraries.
    dependency_manifest = binary.with_suffix(".deps.json")
    if dependency_manifest.is_file():
        shutil.copy2(dependency_manifest, output / dependency_manifest.name)
    # Keep plugin-private managed dependencies beside the entry assembly. Shared
    # Avalonia and host contracts must retain one type identity from the host.
    for dependency in binary.parent.glob("*.dll"):
        if dependency.name == assembly or dependency.name.startswith("Avalonia.") or dependency.name in (
            "Vcc.Office.Plugin.Abstractions.dll", "Vcc.Office.CoreShell.dll", "Vcc.Office.PluginHost.dll", "SkiaSharp.dll"
        ):
            continue
        shutil.copy2(dependency, output / dependency.name)
    # Preserve RID-specific native and managed runtime assets used by plugin dependencies.
    runtimes = binary.parent / "runtimes"
    if runtimes.is_dir():
        shutil.copytree(runtimes, output / "runtimes", dirs_exist_ok=True)
    print(f"Staged {plugin_id}: {output / assembly}")

# VCC-0827: create independently installable ZIPs without new workflow artifacts.
packages = destination.parent / "PluginPackages"
packages.mkdir(parents=True, exist_ok=True)
for plugin_directory in sorted(destination.iterdir()):
    if not plugin_directory.is_dir() or not (plugin_directory / "plugin.json").is_file():
        continue
    with zipfile.ZipFile(packages / (plugin_directory.name + ".zip"), "w", compression=zipfile.ZIP_DEFLATED) as archive:
        for item in sorted(plugin_directory.rglob("*")):
            if item.is_file():
                archive.write(item, item.relative_to(plugin_directory).as_posix())
