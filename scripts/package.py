"""Build clean, self-contained DBGC archives using the installed .NET SDK."""
import argparse
import hashlib
import json
import os
import plistlib
import shutil
import stat
import struct
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED, ZipInfo

root = Path(__file__).resolve().parents[1]
project = root / "src/DBGC.Desktop"
out = root / "artifacts"
out.mkdir(exist_ok=True)
schema = Path("schemas/staging/0.83.json")
mac_bundle = "DOSBox Staging.app"
mac_emulator = f"Emulators/Staging/{mac_bundle}/Contents/MacOS/dosbox"
mac_sha256 = "a016f04c25b0c27cc3dfa4165cd7242feb36d647fc9b3e4990ca83257d1012ad"


def require(ok, reason):
    if not ok:
        raise RuntimeError(reason)


def icon(resources):
    # Preserve the user's original 256-pixel PNG inside an ICNS container.
    ico = (project / "Assets/dbgc.ico").read_bytes()
    count = struct.unpack_from("<H", ico, 4)[0]
    for i in range(count):
        width, height, size, offset = struct.unpack_from("<BB6xII", ico, 6 + i*16)
        png = ico[offset:offset+size]
        if width == height == 0 and png.startswith(b"\x89PNG\r\n\x1a\n"):
            data = struct.pack(">4sI4sI", b"icns", size+16, b"ic08", size+8) + png
            (resources / "DBGC.icns").write_bytes(data)
            return
    raise ValueError("Expected a 256px PNG in dbgc.ico")


def notices(dest, rid, app, assets_file):
    dest.mkdir()
    assets = json.loads(assets_file.read_text(encoding="utf-8-sig"))
    cache = [Path(p) for p in assets["packageFolders"]]
    config = json.loads((app / "DBGC.Desktop.runtimeconfig.json").read_text())
    version = config["runtimeOptions"]["includedFrameworks"][0]["version"]
    packages = {k: v["path"] for k, v in assets["libraries"].items() if v["type"] == "package"}
    packages[f"Microsoft.NETCore.App.Runtime.{rid}/{version}"] = f"microsoft.netcore.app.runtime.{rid}/{version}"
    lines = ["Build dependencies and package license metadata (including build-only packages)"]
    for name, rel in packages.items():
        folder = next(p / rel for p in cache if (p / rel).is_dir())
        doc = ET.parse(next(folder.glob("*.nuspec")))
        def field(key):
            return doc.findtext(".//{*}" + key) or ""
        lines.append(f"{name} | {field('authors')} | {field('license') or field('licenseUrl')} | {field('projectUrl')}")
        for f in folder.iterdir():
            if f.is_file() and f.name.lower().startswith(("license", "third-party", "notice", "copying")):
                shutil.copyfile(f, dest / (name.replace("/", "-") + "-" + f.name))
    (dest / "packages.txt").write_text("\n".join(lines), encoding="utf-8")


def bundle_mac(base):
    dmg = root / "local/Emulators/Staging-Mac/dosbox-staging-macOS-v0.83.1.dmg"
    require(dmg.is_file(), f"Missing {dmg}")
    require(hashlib.sha256(dmg.read_bytes()).hexdigest() == mac_sha256, "Unexpected Staging 0.83.1 DMG checksum")
    dest = base / "Emulators/Staging"
    dest.mkdir(parents=True)
    if sys.platform == "darwin":
        mount = base.parent / "dmg"
        subprocess.run(["hdiutil", "attach", "-readonly", "-nobrowse", "-mountpoint", mount, dmg], check=True)
        try:
            shutil.copytree(mount / mac_bundle, dest / mac_bundle, symlinks=True)
        finally:
            subprocess.run(["hdiutil", "detach", mount], check=True)
    else:
        candidates = [root / "local/tools/7zip/7z.exe",
                      Path(os.environ.get("ProgramFiles", "C:/Program Files")) / "7-Zip/7z.exe"]
        tool = next((p for p in candidates if p.is_file()), None) or shutil.which("7zz") or shutil.which("7z")
        require(tool, "Install full 7-Zip with APFS support or place 7z.exe and 7z.dll in local/tools/7zip/")
        subprocess.run([tool, "x", "-sns-", f"-o{dest}", dmg, mac_bundle], check=True)
    contents = dest / mac_bundle / "Contents"
    meta = plistlib.loads((contents / "Info.plist").read_bytes())
    require(meta["CFBundleExecutable"] == "dosbox" and meta["CFBundleShortVersionString"].startswith("0.83.1"),
            "Unexpected DOSBox bundle")
    binary = (base / mac_emulator).read_bytes()
    magic, count = struct.unpack_from(">II", binary)
    require(magic == 0xcafebabe and any(struct.unpack_from(">I", binary, 8 + i*20)[0] == 0x0100000c
            for i in range(count)), "Expected universal DOSBox with arm64 slice")
    for rel in ("SharedSupport/LICENSE", "doc/licenses/GPL-2.0.txt", "_CodeSignature/CodeResources"):
        require((contents / rel).is_file(), rel)
    require(sum(p.is_file() for p in contents.rglob("*")) == 665, "Incomplete Staging 0.83.1 bundle")


def archive(base, name, bundled):
    target = out / (name + ".zip")
    staging = base.parent / target.name
    with ZipFile(staging, "w", ZIP_DEFLATED, compresslevel=5) as z:
        for f in sorted(base.rglob("*")):
            require(not f.is_symlink(), f)
            if not f.is_file():
                continue
            rel = f.relative_to(base).as_posix()
            require(f.suffix.lower() not in {".pdb", ".sav", ".sf2", ".sf3", ".bak", ".db", ".log", ".bat"}
                    and f.name.lower() not in {"game.json", "layout.json", "machine.json", "fd2.exe", "koukai2.com"}
                    and ".dbgc/" not in rel.lower(), rel)
            data = f.read_bytes()
            for private in (str(root), str(Path.home()), str(root).replace("\\", "/")):
                for codec in ("utf-8", "utf-16le"):
                    require(private.encode(codec) not in data, f"Personal path: {rel}")
            info = ZipInfo(rel)
            info.create_system = 3
            mode = 0o755 if rel == mac_emulator or f.name in {"DBGC", "createdump"} or f.suffix in {".dylib", ".exe"} else 0o644
            info.external_attr = (stat.S_IFREG | mode) << 16
            z.writestr(info, data, compress_type=ZIP_DEFLATED, compresslevel=5)
    with ZipFile(staging) as z:
        require(z.testzip() is None, "CRC failure")
        if "osx" in name:
            require(z.getinfo("DBGC.app/Contents/MacOS/DBGC").external_attr >> 16 & 0o111, "missing executable bit")
            if bundled:
                require(z.getinfo(mac_emulator).external_attr >> 16 & 0o111, "DOSBox cannot execute")
        elif bundled:
            z.getinfo("DBGC/Emulators/Staging/dosbox.exe")
    staging.replace(target)
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    target.with_suffix(".zip.sha256").write_text(f"{digest}  {target.name}\n", encoding="ascii")
    print(target, digest, flush=True)


def build(rid, bundled, local):
    mac = rid == "osx-arm64"
    with tempfile.TemporaryDirectory(dir=out) as tmp:
        base = Path(tmp) / "package"
        contents = base / "DBGC.app/Contents"
        app = contents / "MacOS" if mac else base / "DBGC"
        resources = contents / "Resources" if mac else app
        app.mkdir(parents=True)
        resources.mkdir(exist_ok=True)
        work = Path(tmp) / "build"
        subprocess.run(["dotnet", "publish", str(project), "-c", "Release", "-r", rid,
                        "--artifacts-path", str(work), "--self-contained", "true",
                        "-p:DebugType=None", "-p:DebugSymbols=false", "-o", str(app)], check=True)
        for pdb in app.glob("*.pdb"):
            pdb.unlink()
        for file in ("Avalonia.Controls.dll", "DBGC.Desktop.dll", "DBGC.Core.dll",
                     "libe_sqlite3.dylib" if mac else "e_sqlite3.dll",
                     "libcoreclr.dylib" if mac else "coreclr.dll"):
            require((app / file).stat().st_size > 0, file)
        require((app / schema).read_bytes() == (root / schema).read_bytes(), "Schema mismatch")
        require(not (app / "Emulators").exists(), "Unexpected emulator")
        shutil.copyfile(root / "docs/stage08/README.txt", resources / "README.txt")
        for notice in ("LICENSE", "NOTICE"):
            shutil.copyfile(root / notice, resources / notice)
        notices(resources / "Notices", rid, app, work / "obj/DBGC.Desktop/project.assets.json")
        if mac:
            icon(resources)
            metadata = dict(CFBundleName="DBGC", CFBundleDisplayName="DBGC", CFBundlePackageType="APPL",
                            CFBundleIdentifier="org.dbgc.desktop", CFBundleExecutable="DBGC",
                            CFBundleVersion="10", CFBundleShortVersionString="1.1.0",
                            CFBundleIconFile="DBGC.icns", NSHighResolutionCapable=True)
            (contents / "Info.plist").write_bytes(plistlib.dumps(metadata))
            exe = app / "DBGC"
            (app / "DBGC.Desktop").rename(exe)
            require(exe.read_bytes()[:8] == bytes.fromhex("cffaedfe0c000001"), "Not arm64 Mach-O")
            exe.chmod(0o755)
            (app / "createdump").chmod(0o755)
            if sys.platform == "darwin":
                subprocess.run(["codesign", "--verify", "--deep", "--strict", str(contents.parent)], check=False)
        else:
            (app / "DBGC.Desktop.exe").rename(app / "DBGC.exe")
        if bundled and mac:
            bundle_mac(base)
        elif bundled:
            stage = root / "local/Emulators/Staging"
            for f in ("dosbox.exe", "SDL2.dll", "LICENSE.txt", "doc/licenses/GPL-2.0.txt", "resources/drives/y.conf"):
                require((stage / f).is_file(), f)
            require("0.83.1" in (stage / "README.txt").read_text(), "Expected Staging 0.83.1")
            for f in stage.rglob("*"):
                require(not f.is_symlink() and not getattr(f, "is_junction", lambda: False)(), f)
                if f.is_file() and f.parent == stage:
                    require(f.suffix.lower() == ".dll" or f.name in
                            {"README.txt", "LICENSE.txt", "dosbox.exe", "dosbox_with_debugger.exe"}, f)
                require(f.relative_to(stage).parts[0] in {"doc","plugins","resources"} or f.is_file() and f.parent == stage, f)
            shutil.copytree(stage, app / "Emulators/Staging")
            (app / "Emulators/Staging/dosbox-staging.conf").touch()
        suffix = "-local" if local else "" if bundled else "-external"
        archive(base, "DBGC-" + rid + suffix, bundled)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--local", action="store_true", help="use the legacy -local suffix for bundled ZIPs")
    mode.add_argument("--external", action="store_true", help="build without Staging, using the -external suffix")
    parser.add_argument("--rid", choices=["win-x64", "osx-arm64"])
    args = parser.parse_args()
    for platform in ([args.rid] if args.rid else ["win-x64", "osx-arm64"]):
        build(platform, not args.external, args.local)
