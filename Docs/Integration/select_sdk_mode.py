"""Resolve an explicitly selected YoFa SDK payload before changing a receiving Unity game."""

import argparse
import json
from pathlib import Path
import sys


def installed_modes(receiver, manifest):
    package = "com.yofagames.native-bridge"
    package_root = receiver / "Packages"
    dependencies = json.loads(manifest.read_text(encoding="utf-8-sig"))["dependencies"]
    lockfile = package_root / "packages-lock.json"
    resolved = json.loads(lockfile.read_text(encoding="utf-8-sig"))["dependencies"] if lockfile.is_file() else {}
    native = package in dependencies or package in resolved or (package_root / package).exists()
    unity_package = "com.yofagames.unity-services"
    unity = unity_package in dependencies or unity_package in resolved or (package_root / unity_package).exists()
    for parent in (receiver / "Assets", package_root, receiver / "Library/PackageCache"):
        if not parent.is_dir():
            continue
        for path in parent.rglob("*.asmdef"):
            if parent.name == "PackageCache":
                cached_package = path.relative_to(parent).parts[0].split("@")[0]
                if cached_package not in resolved:
                    continue
            if any(part.endswith("~") for part in path.relative_to(parent).parts):
                continue
            name = json.loads(path.read_text(encoding="utf-8-sig")).get("name")
            native |= name == "YoFaGames.Native"
            unity |= name == "YoFaGameServices.Core"
    return unity, native


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--mode", choices=("unity", "native"), required=True,
                        help="Ask the developer to choose Unity SDKs or Native adapters after export.")
    parser.add_argument("--receiver", type=Path, required=True)
    options = parser.parse_args()
    root = Path(__file__).resolve().parents[2]
    receiver = options.receiver.resolve()
    manifest = receiver / "Packages/manifest.json"
    if not (receiver / "Assets").is_dir() or not manifest.is_file():
        parser.error("--receiver must identify the receiving Unity project with Assets and Packages/manifest.json.")
    package = "com.yofagames.native-bridge"
    embedded = receiver / "Packages" / package
    try:
        unity_present, native_present = installed_modes(receiver, manifest)
    except (KeyError, ValueError, OSError) as error:
        parser.error(str(error))
    if (options.mode == "native" and unity_present) or (options.mode == "unity" and native_present):
        parser.error("The receiver contains the other YoFa mode. Ask the owner about migration before copying or removing anything.")
    if options.mode == "native":
        result = {"mode": "native", "packageSource": str(root / "NativeMode"), "embeddedDestination": str(embedded),
                  "installed": native_present, "guide": str(root / "NativeMode/README.md")}
    else:
        result = {"mode": "unity", "installed": unity_present, "guide": str(root / "Docs/Integration/README.md"),
                  "packageName": "com.yofagames.unity-services"}
        planner = root / ".agents/skills/yofa-plugin/scripts/yofaplugin_receiver_plan.py"
        if planner.is_file():
            result["modulePlanner"] = str(planner)
    print(json.dumps(result, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
