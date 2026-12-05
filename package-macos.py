#!/usr/bin/env python3
"""Package the published .NET output into a macOS .app bundle and zip it.

Usage: python package-macos.py <rid> <publish-dir> <output-zip>
  rid = osx-arm64 or osx-x64
"""
import os
import plistlib
import shutil
import sys
import zipfile

APP_NAME = "MQTT喊人"
BUNDLE_ID = "com.mqttcaller.app"
VERSION = "1.2.0"
EXEC = "MqttCaller"


def build_bundle(rid: str, publish_dir: str, work: str) -> str:
    app = os.path.join(work, f"{APP_NAME}.app")
    if os.path.exists(app):
        shutil.rmtree(app)

    contents = os.path.join(app, "Contents")
    macos = os.path.join(contents, "MacOS")
    resources = os.path.join(contents, "Resources")
    for d in (macos, resources):
        os.makedirs(d, exist_ok=True)

    # Copy every published file (executable + native dylibs) next to the binary.
    for name in os.listdir(publish_dir):
        s = os.path.join(publish_dir, name)
        if not os.path.isfile(s):
            continue
        d = os.path.join(macos, name)
        shutil.copy2(s, d)
        os.chmod(d, 0o755)

    # Info.plist
    info = {
        "CFBundleName": APP_NAME,
        "CFBundleDisplayName": APP_NAME,
        "CFBundleExecutable": EXEC,
        "CFBundleIdentifier": BUNDLE_ID,
        "CFBundlePackageType": "APPL",
        "CFBundleShortVersionString": VERSION,
        "CFBundleVersion": "1",
        "CFBundleInfoDictionaryVersion": "6.0",
        "LSMinimumSystemVersion": "11.0",
        "NSHighResolutionCapable": True,
        "LSApplicationCategoryType": "public.app-category.utilities",
        "NSCameraUsageDescription": "",
        "NSMicrophoneUsageDescription": "",
    }
    with open(os.path.join(contents, "Info.plist"), "wb") as f:
        plistlib.dump(info, f)

    icon = os.path.join("Assets", "icon.icns")
    if os.path.exists(icon):
        shutil.copy2(icon, os.path.join(resources, "icon.icns"))
        with open(os.path.join(contents, "Info.plist"), "wb") as f:
            info["CFBundleIconFile"] = "icon"
            plistlib.dump(info, f)

    return app


def zip_bundle(app: str, out_zip: str) -> None:
    """Zip preserving unix permissions so the binary stays executable."""
    if os.path.exists(out_zip):
        os.remove(out_zip)

    base = os.path.dirname(app)
    with zipfile.ZipFile(out_zip, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for root, dirs, files in os.walk(app):
            dirs.sort()
            for name in sorted(files):
                full = os.path.join(root, name)
                arc = os.path.relpath(full, base)
                st = os.stat(full)
                mode = 0o755 if (st.st_mode & 0o111) else 0o644
                zi = zipfile.ZipInfo(arc)
                zi.external_attr = (mode | 0o100000) << 16
                zi.compress_type = zipfile.ZIP_DEFLATED
                with open(full, "rb") as fh:
                    z.writestr(zi, fh.read())


def main():
    if len(sys.argv) < 4:
        print(__doc__)
        sys.exit(1)
    rid, publish_dir, out_zip = sys.argv[1], sys.argv[2], sys.argv[3]
    work = os.path.join("dist", rid)
    os.makedirs(work, exist_ok=True)
    app = build_bundle(rid, publish_dir, work)
    zip_bundle(app, out_zip)
    print(f"{rid}: {out_zip} ({os.path.getsize(out_zip)/1024/1024:.1f} MB)")


if __name__ == "__main__":
    main()
