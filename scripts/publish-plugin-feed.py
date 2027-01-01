"""Stage a tested Xaiver ZIP and its Dalamud index in an existing distribution checkout."""
import argparse
import hashlib
import json
import re
import shutil
import stat
import struct
import subprocess
import time
import zipfile
import zlib
from pathlib import Path, PurePosixPath


def version_tuple(value):
    if not isinstance(value, str) or not re.fullmatch(r"(?:0|[1-9][0-9]*)(?:\.(?:0|[1-9][0-9]*)){3}", value):
        raise ValueError(f"Expected a four-part assembly version, got {value!r}")
    parts = value.split(".")
    if any(len(part) > 5 or int(part) > 65534 for part in parts):
        raise ValueError("Each assembly version component must fit the .NET assembly format")
    return tuple(map(int, parts))


def read_json(data):
    def unique_fields(pairs):
        fields = {}
        for key, value in pairs:
            if key in fields:
                raise ValueError(f"Duplicate JSON key: {key!r}")
            fields[key] = value
        return fields
    return json.loads(data, object_pairs_hook=unique_fields)


MAX_PACKAGE_BYTES = 32 * 1024 * 1024  # Far above the current standalone release; both ZIP and expanded data are bounded.

OWNED_ASSEMBLIES = frozenset({"XaiverRotation", "RotationEngine"})
PACKAGE_REQUIRED = frozenset({
    "XaiverRotation.dll", "XaiverRotation.json", "XaiverRotation.deps.json", "RotationEngine.dll",
    "XaiverRotation-LICENSE.txt",
})
THIRD_PARTY_NOTICES = "XaiverRotation-THIRD-PARTY-NOTICES.txt"
PACKAGE_ALLOWED = PACKAGE_REQUIRED | {"XaiverRotation-Icon.png", "XaiverRotation.pdb", "RotationEngine.pdb", THIRD_PARTY_NOTICES}


COMBINED_LICENSE = "XaiverRotation-AGPL-3.0-LICENSE.txt"
COMBINED_NOTICE = "XaiverRotation-BUILT-IN-VISUALS-NOTICE.md"
BUILT_IN_ASSETS = {
    COMBINED_LICENSE: "LICENSE",
    COMBINED_NOTICE: "BUILT-IN-VISUALS-NOTICE.md",
}
BUILT_IN_ASSETS.update({
    f"BuiltInVisualSources/{component}/{filename}": f"src/DalamudPlugin/BuiltInVisualSources/{component}/{filename}"
    for component in ("DebuffBand", "CountdownFlare")
    for filename in ("AGPL-3.0-LICENSE.txt", "MIT-PROTOCOL-LICENSE.txt", "UPSTREAM-MODIFICATIONS.md")
})
BUILT_IN_ASSETS.update({
    f"VisualAssets/CountdownFlare/{filename}": f"src/DalamudPlugin/VisualAssets/CountdownFlare/{filename}"
    for filename in ("Cinzel-Black.ttf", "MaruDamage-OFL.txt", "MaruDamage-Regular.ttf",
        "NewRocker-Regular.ttf", "OFL-Cinzel.txt", "OFL-NewRocker.txt", "OFL-PressStart2P.txt",
        "OFL.txt", "PressStart2P-Regular.ttf", "ZenDots-Regular.ttf")
})
SOURCE_NAME = "XaiverRotation-CorrespondingSource.zip"


def source_url(repository, version):
    return f"https://raw.githubusercontent.com/{repository}/plugin-dist/packages/{version}/{SOURCE_NAME}"


def package_entries(package, *, windows_paths=False):
    entries = {}
    if len(package.infolist()) > len(PACKAGE_ALLOWED | BUILT_IN_ASSETS.keys()):
        raise ValueError("Too many installer archive members")
    for entry in package.infolist():
        raw = entry.orig_filename
        name = raw.replace("\\", "/") if windows_paths else raw
        if (not name or "\\" in name or ":" in name or "\x00" in raw
                or any(part in ("", ".", "..") for part in name.split("/"))
                or PurePosixPath(name).is_absolute()
                or (windows_paths and "/" in raw and "\\" in raw)
                or name.casefold() in (existing.casefold() for existing in entries)):
            raise ValueError("Unexpected archive paths")
        if (entry.is_dir() or entry.external_attr & 0x10
            or (entry.create_system == 3 and stat.S_IFMT(entry.external_attr >> 16) not in (0, stat.S_IFREG))):
            raise ValueError("Every archive member must be a regular file")
        if entry.compress_type not in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED) or entry.flag_bits & 1:
            raise ValueError("Unsupported installer archive compression or encryption")
        entries[name] = entry
    combined = bool(entries.keys() & BUILT_IN_ASSETS.keys())
    allowed = PACKAGE_ALLOWED | (BUILT_IN_ASSETS.keys() if combined else set())
    required = PACKAGE_REQUIRED | (BUILT_IN_ASSETS.keys() | {THIRD_PARTY_NOTICES} if combined else set())
    if not entries.keys() <= allowed:
        raise ValueError("The archive contains files outside the Xaiver package allowlist")
    if not required <= entries.keys() or any(entries[name].file_size == 0 for name in required):
        raise ValueError("The standalone plugin package is incomplete or corrupted")
    if sum(e.file_size for e in entries.values()) > MAX_PACKAGE_BYTES or package.testzip() is not None:
        raise ValueError("The expanded package size exceeds the release limit or package is corrupted")
    return entries, combined


def canonicalize_windows_package(archive, destination):
    # Only the known exact allowlist can pass, and raw names must be legal before normalizing.
    if archive.resolve() == destination.resolve() or destination.exists() or destination.is_symlink():
        raise ValueError("Canonical output must be a new, distinct file")
    if archive.stat().st_size > MAX_PACKAGE_BYTES:
        raise ValueError("The compressed package size exceeds the release limit")
    with zipfile.ZipFile(archive) as source:
        entries, _ = package_entries(source, windows_paths=True)
        with zipfile.ZipFile(destination, "x", compression=zipfile.ZIP_DEFLATED) as output:
            for name, info in sorted(entries.items()):
                canonical = zipfile.ZipInfo(name, date_time=(1980, 1, 1, 0, 0, 0))
                canonical.compress_type = zipfile.ZIP_DEFLATED
                canonical.create_system = 3
                canonical.external_attr = (stat.S_IFREG | 0o644) << 16
                output.writestr(canonical, source.read(info))
    return destination


def verify_corresponding_source(archive, source_commit, source_root):
    if not archive.is_file() or archive.is_symlink() or archive.stat().st_size > MAX_PACKAGE_BYTES:
        raise ValueError("Missing or oversized corresponding source archive")
    # Exact deterministic git-produced archive of the checked-out source, not a caller-supplied arbitrary tree.
    commit = subprocess.check_output(["git", "-C", str(source_root), "rev-parse", "HEAD"], text=True).strip()
    if commit != source_commit:
        raise ValueError("Corresponding source checkout is not the requested release commit")
    if subprocess.run(["git", "-C", str(source_root), "diff", "--quiet", "HEAD", "--"]).returncode != 0:
        raise ValueError("Corresponding source checkout has modified tracked files")
    expected = subprocess.check_output(["git", "-C", str(source_root), "archive", "--format=zip", source_commit])
    if archive.read_bytes() != expected:
        raise ValueError("Corresponding source archive does not match the exact release commit")
    with zipfile.ZipFile(archive) as source:
        if source.testzip() is not None or source.comment.decode("ascii") != source_commit:
            raise ValueError("Corresponding source archive integrity or commit mismatch")
        required = frozenset(BUILT_IN_ASSETS.values()) | {"LICENSE", "LICENSE-MIT-XAIVER.txt", "THIRD-PARTY-NOTICES.txt",
            "src/DalamudPlugin/XaiverBuiltInVisuals.cs", "src/DalamudPlugin/XaiverRotation.Dalamud.csproj",
            "scripts/publish-plugin-feed.py", ".github/workflows/ci.yml"}
        if not required <= set(source.namelist()):
            raise ValueError("Corresponding source archive is incomplete")
    return hashlib.sha256(expected).hexdigest()


def verify_dependency_manifest(package):
    deps = read_json(package.read("XaiverRotation.deps.json"))
    libraries = deps.get("libraries") if isinstance(deps, dict) else None
    if not isinstance(libraries, dict) or len(libraries) != len(OWNED_ASSEMBLIES) or {
        identity.partition("/")[0] for identity in libraries
    } != OWNED_ASSEMBLIES or any(not isinstance(info, dict) or info.get("type") != "project" for info in libraries.values()):
        raise ValueError("Expected only the two Xaiver project assemblies in the dependency manifest")
    versions = {}
    for identity in libraries:
        name, separator, version = identity.partition("/")
        if not separator or not version or "/" in version:
            raise ValueError("Invalid project identity in the plugin dependency manifest")
        versions[name] = version
    targets = deps.get("targets")
    if not isinstance(targets, dict) or not targets:
        raise ValueError("The plugin dependency manifest has no runtime target")
    if "runtimeTarget" in deps:
        runtime_target = deps["runtimeTarget"]
        target_name = runtime_target.get("name") if isinstance(runtime_target, dict) else None
        if not isinstance(target_name, str) or target_name not in targets:
            raise ValueError("The declared runtime target is absent from the bundled dependency manifest")
    elif len(targets) != 1:
        raise ValueError("A manifest with multiple targets must identify the declared runtime target")
    for target in targets.values():
        if not isinstance(target, dict) or target.keys() != libraries.keys():
            raise ValueError("Unexpected runtime target in the dependency manifest")
        for identity, info in target.items():
            name = identity.partition("/")[0]
            runtime = info.get("runtime") if isinstance(info, dict) else None
            dependencies = info.get("dependencies", {}) if isinstance(info, dict) else None
            if not isinstance(runtime, dict) or set(runtime) != {f"{name}.dll"} or not isinstance(dependencies, dict) or not dependencies.keys() <= OWNED_ASSEMBLIES:
                raise ValueError("Unexpected runtime dependency in the plugin package")
            expected_dependencies = {"RotationEngine": versions["RotationEngine"]} if name == "XaiverRotation" else {}
            if dependencies != expected_dependencies:
                raise ValueError("Runtime dependency version does not match the bundled RotationEngine project")


def verify_icon(icon):
    if (
        len(icon) < 33
        or icon[:16] != b"\x89PNG\r\n\x1a\n\x00\x00\x00\x0dIHDR"
        or struct.unpack(">II", icon[16:24]) != (512, 512)
    ):
        raise ValueError("The installer icon must be a 512 × 512 PNG")
    position = 8
    has_data = False
    while position + 12 <= len(icon):
        length = struct.unpack_from(">I", icon, position)[0]
        kind = icon[position + 4:position + 8]
        end = position + 8 + length
        if end + 4 > len(icon) or zlib.crc32(icon[position + 4:end]) != struct.unpack_from(">I", icon, end)[0]:
            break
        position = end + 4
        if kind == b"IDAT" and length:
            has_data = True
        if kind == b"IEND":
            if has_data and length == 0 and position == len(icon):
                return
            break
    raise ValueError("The installer icon has incomplete or corrupted PNG data")


def verify_package(archive, *, icon=None, license_path=None, notices_path=None, repository="Xeagate/XaiverRotation", source_root=None):
    if archive.stat().st_size > MAX_PACKAGE_BYTES:
        raise ValueError("The compressed package size exceeds the release limit")
    with zipfile.ZipFile(archive) as package:
        entries, combined = package_entries(package)
        members = list(entries)
        if source_root is not None and (source_root / "LICENSE-MIT-XAIVER.txt").is_file() and not combined:
            raise ValueError("Combined source checkout requires complete built-in visual assets")
        if combined:
            if source_root is None:
                raise ValueError("Built-in visual assets require the exact source checkout")
            for filename, relative in BUILT_IN_ASSETS.items():
                actual = package.read(filename)
                expected = (source_root / relative).read_bytes()
                if filename.endswith((".md", ".txt")):
                    actual, expected = actual.replace(b"\r\n", b"\n"), expected.replace(b"\r\n", b"\n")
                if actual != expected:
                    raise ValueError(f"Built-in visual asset does not match source: {filename}")
        if license_path is not None:
            # A Windows working tree can use CRLF while the publisher checkout uses LF.
            packaged_license = package.read("XaiverRotation-LICENSE.txt").replace(b"\r\n", b"\n")
            expected_license = license_path.read_bytes().replace(b"\r\n", b"\n")
            if packaged_license != expected_license:
                raise ValueError("The bundled license does not match the project license")
        if notices_path is not None:
            if THIRD_PARTY_NOTICES not in members or package.read(THIRD_PARTY_NOTICES).replace(b"\r\n", b"\n") != notices_path.read_bytes().replace(b"\r\n", b"\n"):
                raise ValueError("The bundled third-party notices are missing or do not match")
        verify_dependency_manifest(package)
        manifest = read_json(package.read("XaiverRotation.json"))
        bundled_icon = package.read("XaiverRotation-Icon.png") if icon is not None and "XaiverRotation-Icon.png" in members else None
        embedded_icon_present = bool(bundled_icon) and bundled_icon in package.read("XaiverRotation.dll")
    if (not isinstance(manifest, dict) or manifest.get("InternalName") != "XaiverRotation"
        or type(manifest.get("DalamudApiLevel")) is not int or manifest["DalamudApiLevel"] != 15):
        raise ValueError("Only XaiverRotation API 15 packages belong on this feed")
    if manifest.get("Name") != "Xaiver Rotation":
        raise ValueError("The Xaiver Rotation plugin display name must use its brand spelling")

    version = manifest.get("AssemblyVersion")
    expected_author = ("Xaiver｜Maintained by Xiaoye"
                       if version_tuple(version) >= (0, 1, 432, 0) else "Xaiver")
    if manifest.get("Author") != expected_author:
        raise ValueError("The plugin author must match the Xaiver project identity and versioned maintenance attribution")
    if not isinstance(manifest.get("Description"), str) or not manifest["Description"].strip():
        raise ValueError("The plugin manifest requires a description")
    if combined and source_url(repository, version) not in manifest["Description"]:
        raise ValueError("The combined distribution manifest must offer its exact corresponding source")
    icon_bytes = None
    if icon is not None:
        if icon.stat().st_size > MAX_PACKAGE_BYTES:
            raise ValueError("The installer icon exceeds the release size limit")
        icon_bytes = icon.read_bytes()
        verify_icon(icon_bytes)
        icon_url = f"https://raw.githubusercontent.com/{repository}/plugin-dist/packages/{version}/icon.png"
        if manifest.get("IconUrl") != icon_url:
            raise ValueError("The installed manifest icon URL does not match the published version")
        if bundled_icon != icon_bytes:
            raise ValueError("The installer ZIP does not contain the exact published icon")
        if not embedded_icon_present:
            raise ValueError("The plugin assembly does not contain the embedded branding resource")
    return manifest, icon_bytes


def stage_package(archive, dist, source_commit, run_id, repository="Xeagate/XaiverRotation", *, icon=None, license_path=None, notices_path=None, source_root=None, corresponding_source=None):
    if repository != "Xeagate/XaiverRotation":
        raise ValueError("Publishing is restricted to the XaiverRotation repository")
    if not re.fullmatch(r"[0-9a-f]{40}", source_commit) or not re.fullmatch(r"[0-9]+", run_id):
        raise ValueError("A concrete source commit and CI run are required")
    if any(path.is_symlink() for path in (dist, dist / "repo.json", dist / "latest.json", dist / "packages")):
        raise ValueError("A distribution path cannot be a symlink")
    if not dist.is_dir() or not (dist / "repo.json").is_file():
        raise ValueError("An existing distribution checkout is required")
    proof_path = dist / "latest.json"
    if proof_path.exists() and not proof_path.is_file():
        raise ValueError("The distribution proof path must be an ordinary file")
    manifest, icon_bytes = verify_package(archive, icon=icon, license_path=license_path, notices_path=notices_path, repository=repository, source_root=source_root)
    with zipfile.ZipFile(archive) as package:
        combined = COMBINED_LICENSE in package.namelist()
    if combined and (corresponding_source is None or source_root is None):
        raise ValueError("Combined package requires complete corresponding source")
    if not combined and corresponding_source is not None:
        raise ValueError("Unexpected corresponding source for legacy package")
    source_digest = verify_corresponding_source(corresponding_source, source_commit, source_root) if combined else None
    version = manifest["AssemblyVersion"]
    current = read_json((dist / "repo.json").read_text(encoding="utf-8"))
    if len(current) != 1 or current[0].get("InternalName") != "XaiverRotation":
        raise ValueError("Unexpected destination feed")
    if version_tuple(version) <= version_tuple(current[0]["AssemblyVersion"]):
        return False  # Older or rebuilt commits cannot overwrite published versions.

    relative = Path("packages") / version / "XaiverRotation.zip"
    destination = dist / relative
    if destination.parent.is_symlink():
        raise ValueError("A version directory cannot be a symlink")
    if destination.exists() or destination.is_symlink():
        raise ValueError("An immutable versioned ZIP is already present")
    prefix = f"https://raw.githubusercontent.com/{repository}/plugin-dist"
    url = f"{prefix}/{relative.as_posix()}"
    digest = hashlib.sha256(archive.read_bytes()).hexdigest()
    testing_fields = {"TestingAssemblyVersion", "TestingDalamudApiLevel", "DownloadLinkTesting"}
    index = [{
        **{key: value for key, value in manifest.items() if key not in testing_fields},
        "Description": manifest["Description"] + " 國際服實機驗收持續進行中。",
        "IsHide": False, "IsTestingExclusive": False,
        "DownloadLinkInstall": url, "DownloadLinkUpdate": url,
        "LastUpdate": int(time.time()),
    }]
    proof = {"version": version, "sourceCommit": source_commit,
             "workflowRun": f"https://github.com/{repository}/actions/runs/{run_id}", "sha256": digest}

    if icon_bytes is not None:
        icon_relative = relative.with_name("icon.png")
        icon_destination = dist / icon_relative
        if icon_destination.exists() or icon_destination.is_symlink():
            raise ValueError("An immutable versioned icon is already present")
        icon_url = f"{prefix}/{icon_relative.as_posix()}"
        index[0]["IconUrl"] = icon_url
        proof["iconSha256"] = hashlib.sha256(icon_bytes).hexdigest()

    if combined:
        source_destination = destination.with_name(SOURCE_NAME)
        if source_destination.exists() or source_destination.is_symlink():
            raise ValueError("An immutable corresponding source archive is already present")
        proof["sourceArchiveSha256"] = source_digest
        proof["sourceArchiveUrl"] = source_url(repository, version)
        proof["license"] = "AGPL-3.0-only"
    destination.parent.mkdir(parents=True, exist_ok=True)
    if combined:
        shutil.copyfile(corresponding_source, source_destination)
    if icon_bytes is not None:
        icon_destination.write_bytes(icon_bytes)
    shutil.copyfile(archive, destination)
    for name, data in (("repo.json", index), ("latest.json", proof)):
        (dist / name).write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return True


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, required=True)
    parser.add_argument("--verify-only", action="store_true")
    parser.add_argument("--dist", type=Path)
    parser.add_argument("--commit")
    parser.add_argument("--run")
    parser.add_argument("--icon", type=Path, required=True)
    parser.add_argument("--canonical-output", type=Path)
    parser.add_argument("--corresponding-source", type=Path)
    args = parser.parse_args()
    source_root = Path(__file__).resolve().parents[1]
    if args.canonical_output:
        args.archive = canonicalize_windows_package(args.archive, args.canonical_output)
    license_path = source_root / "LICENSE-MIT-XAIVER.txt"
    if not license_path.is_file():
        license_path = source_root / "LICENSE"
    notices_path = license_path.with_name("THIRD-PARTY-NOTICES.txt")
    if args.verify_only:
        verify_package(args.archive, icon=args.icon, license_path=license_path, notices_path=notices_path, source_root=source_root)
        print("Standalone API 15 package verified.")
        return
    if not (args.dist and args.commit and args.run):
        parser.error("--dist, --commit and --run are required unless using --verify-only")
    changed = stage_package(args.archive, args.dist, args.commit, args.run, icon=args.icon, license_path=license_path, notices_path=notices_path, source_root=source_root, corresponding_source=args.corresponding_source)
    print("Preview staged for publish." if changed else "No new assembly version; feed left unchanged.")


if __name__ == "__main__":
    main()
