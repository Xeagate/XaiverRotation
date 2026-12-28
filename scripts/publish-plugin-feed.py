"""Stage a tested Xaiver ZIP and its Dalamud index in an existing distribution checkout."""
import argparse
import hashlib
import json
import re
import shutil
import stat
import struct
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


def verify_package(archive, *, icon=None, license_path=None, notices_path=None, repository="Xeagate/XaiverRotation"):
    if archive.stat().st_size > MAX_PACKAGE_BYTES:
        raise ValueError("The compressed package size exceeds the release limit")
    with zipfile.ZipFile(archive) as package:
        if sum(entry.file_size for entry in package.infolist()) > MAX_PACKAGE_BYTES:
            raise ValueError("The expanded package size exceeds the release limit")
        members = package.namelist()
        if len(set(members)) != len(members) or any(
            not name or "\\" in name or ":" in name or PurePosixPath(name).is_absolute()
            or ".." in PurePosixPath(name).parts for name in members
        ):
            raise ValueError("Unexpected archive paths")
        if any(entry.is_dir() or (entry.create_system == 3 and
            stat.S_IFMT(entry.external_attr >> 16) not in (0, stat.S_IFREG))
            for entry in package.infolist()):
            raise ValueError("Every archive member must be a regular file")
        if any(entry.compress_type not in (zipfile.ZIP_STORED, zipfile.ZIP_DEFLATED)
               for entry in package.infolist()):
            raise ValueError("The installer ZIP uses an unsupported compression method")
        if not set(members) <= PACKAGE_ALLOWED:
            raise ValueError("The archive contains files outside the Xaiver package allowlist")
        if not PACKAGE_REQUIRED <= set(members) or package.testzip() is not None:
            raise ValueError("The standalone plugin package is incomplete or corrupted")
        if any(package.getinfo(filename).file_size == 0 for filename in PACKAGE_REQUIRED):
            raise ValueError("Required archive members are empty")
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


def stage_package(archive, dist, source_commit, run_id, repository="Xeagate/XaiverRotation", *, icon=None, license_path=None, notices_path=None):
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
    manifest, icon_bytes = verify_package(archive, icon=icon, license_path=license_path, notices_path=notices_path, repository=repository)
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

    destination.parent.mkdir(parents=True, exist_ok=True)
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
    args = parser.parse_args()
    license_path = Path(__file__).resolve().parents[1] / "LICENSE"
    notices_path = license_path.with_name("THIRD-PARTY-NOTICES.txt")
    if args.verify_only:
        verify_package(args.archive, icon=args.icon, license_path=license_path, notices_path=notices_path)
        print("Standalone API 15 package verified.")
        return
    if not (args.dist and args.commit and args.run):
        parser.error("--dist, --commit and --run are required unless using --verify-only")
    changed = stage_package(args.archive, args.dist, args.commit, args.run, icon=args.icon, license_path=license_path, notices_path=notices_path)
    print("Preview staged for publish." if changed else "No new assembly version; feed left unchanged.")


if __name__ == "__main__":
    main()
