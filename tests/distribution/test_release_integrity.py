"""Regression coverage for production publication boundaries."""
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("xaiver_release", ROOT / "scripts" / "publish-plugin-feed.py")
feed = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(feed)


class ReleaseIntegrity(unittest.TestCase):
    def test_only_main_can_publish_to_the_player_feed(self):
        workflow = (ROOT / ".github" / "workflows" / "ci.yml").read_text()
        publisher = workflow.split("\n  plugin-update-feed:\n", 1)[1]
        guard = next(line for line in publisher.splitlines() if line.lstrip().startswith("if:"))
        self.assertTrue(guard.rstrip().endswith("github.ref == 'refs/heads/main'"))
        self.assertNotIn(" || ", guard)

    def test_packaged_dependencies_point_to_the_bundled_engine_version(self):
        for dependencies in ({}, {"RotationEngine": "9.9.9"}):
            with self.subTest(dependencies=dependencies):
                with tempfile.TemporaryDirectory() as name:
                    archive = Path(name) / "package.zip"
                    libraries = {identity: {"type": "project"} for identity in (
                        "XaiverRotation/0.1.173", "RotationEngine/1.0.0")}
                    target = {
                        "XaiverRotation/0.1.173": {"runtime": {"XaiverRotation.dll": {}}, "dependencies": dependencies},
                        "RotationEngine/1.0.0": {"runtime": {"RotationEngine.dll": {}}},
                    }
                    with zipfile.ZipFile(archive, "w") as package:
                        package.writestr("XaiverRotation.deps.json", json.dumps({
                            "libraries": libraries, "targets": {".NETCoreApp,Version=v10.0": target},
                        }))
                    with zipfile.ZipFile(archive) as package, self.assertRaisesRegex(ValueError, "dependency version"):
                        feed.verify_dependency_manifest(package)

    @staticmethod
    def fixture(directory, *, linked_engine=False, icon=None, engine_bytes=b"fixture"):
        archive = directory / "package.zip"
        dist = directory / "dist"
        dist.mkdir()
        (dist / "repo.json").write_text(
            '[{"InternalName":"XaiverRotation","AssemblyVersion":"0.1.173.0"}]')
        manifest = {"Author": "Xaiver", "InternalName": "XaiverRotation", "Name": "Xaiver Rotation", "DalamudApiLevel": 15,
                    "AssemblyVersion": "0.1.174.0", "Description": "Fixture",
                    "IconUrl": "https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/packages/0.1.174.0/icon.png"}
        target = {
            "XaiverRotation/0.1.174": {"runtime": {"XaiverRotation.dll": {}}, "dependencies": {"RotationEngine": "1.0.0"}},
            "RotationEngine/1.0.0": {"runtime": {"RotationEngine.dll": {}}},
        }
        with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_DEFLATED) as package:
            package.writestr("XaiverRotation.json", json.dumps(manifest))
            package.writestr("XaiverRotation.deps.json", json.dumps({
                "libraries": {key: {"type": "project"} for key in target}, "targets": {".NETCoreApp,Version=v10.0": target}}))
            package.writestr("XaiverRotation-LICENSE.txt", "fixture")
            package.writestr("XaiverRotation.dll", b"fixture" + (icon or b""))
            if linked_engine:
                entry = zipfile.ZipInfo("RotationEngine.dll")
                entry.create_system = 3
                entry.external_attr = 0o120777 << 16
                package.writestr(entry, b"another-file")
            else:
                package.writestr("RotationEngine.dll", engine_bytes)
            if icon is not None:
                package.writestr("XaiverRotation-Icon.png", icon)
        return archive, dist

    def test_non_regular_archive_members_are_rejected(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name), linked_engine=True)
            previous = (dist / "repo.json").read_bytes()
            with self.assertRaisesRegex(ValueError, "regular file"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())
            self.assertEqual((dist / "repo.json").read_bytes(), previous)

    def test_existing_versioned_icon_is_immutable_even_without_zip(self):
        icon = ROOT / "assets" / "xaiver-icon.png"
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name), icon=icon.read_bytes())
            version_dir = dist / "packages" / "0.1.174.0"
            version_dir.mkdir(parents=True)
            existing = version_dir / "icon.png"
            existing.write_bytes(b"previous bytes")
            proof_before = (dist / "repo.json").read_bytes()
            with self.assertRaisesRegex(ValueError, "versioned icon"):
                feed.stage_package(archive, dist, "a" * 40, "123", icon=icon)
            self.assertEqual(existing.read_bytes(), b"previous bytes")
            self.assertFalse((version_dir / "XaiverRotation.zip").exists())
            self.assertEqual((dist / "repo.json").read_bytes(), proof_before)

    def test_declared_runtime_target_must_exist(self):
        with tempfile.TemporaryDirectory() as name:
            archive = Path(name) / "package.zip"
            libraries = {identity: {"type": "project"} for identity in (
                "XaiverRotation/0.1.173", "RotationEngine/1.0.0")}
            target = {
                "XaiverRotation/0.1.173": {"runtime": {"XaiverRotation.dll": {}}, "dependencies": {"RotationEngine": "1.0.0"}},
                "RotationEngine/1.0.0": {"runtime": {"RotationEngine.dll": {}}},
            }
            with zipfile.ZipFile(archive, "w") as package:
                package.writestr("XaiverRotation.deps.json", json.dumps({
                    "runtimeTarget": {"name": ".NETCoreApp,Version=v10.0/win-x64"},
                    "libraries": libraries, "targets": {".NETCoreApp,Version=v10.0": target},
                }))
            with zipfile.ZipFile(archive) as package, self.assertRaisesRegex(ValueError, "declared runtime target"):
                feed.verify_dependency_manifest(package)

    def test_expanded_package_size_is_bounded(self):
        from unittest.mock import patch
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name), engine_bytes=b"X" * 4096)
            self.assertLess(archive.stat().st_size, 2048)
            with patch.object(feed, "MAX_PACKAGE_BYTES", 2048, create=True):
                with self.assertRaisesRegex(ValueError, "package size"):
                    feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())


    @staticmethod
    def replace_member(archive, name, replace):
        with zipfile.ZipFile(archive) as package:
            files = {member: package.read(member) for member in package.namelist()}
        files[name] = replace(files[name])
        with zipfile.ZipFile(archive, "w") as package:
            for member, contents in files.items():
                package.writestr(member, contents)

    def test_duplicate_manifest_keys_cannot_disagree_with_other_readers(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            self.replace_member(archive, "XaiverRotation.json", lambda raw:
                b'{"DalamudApiLevel": 14,' + raw[1:])
            with self.assertRaisesRegex(ValueError, "Duplicate JSON key"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())

    def test_assembly_version_parts_fit_the_dotnet_assembly_format(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            self.replace_member(archive, "XaiverRotation.json", lambda raw:
                raw.replace(b'"AssemblyVersion": "0.1.174.0"', b'"AssemblyVersion": "0.1.65536.0"'))
            with self.assertRaisesRegex(ValueError, "assembly version"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())

    def test_api_level_cannot_be_encoded_as_a_fractional_json_type(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            self.replace_member(archive, "XaiverRotation.json", lambda raw:
                raw.replace(b'"DalamudApiLevel": 15', b'"DalamudApiLevel": 15.0'))
            with self.assertRaisesRegex(ValueError, "API 15"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())

    def test_version_parent_must_not_redirect_package_writes(self):
        with tempfile.TemporaryDirectory() as name:
            root = Path(name)
            archive, dist = self.fixture(root)
            redirected = root / "elsewhere"
            redirected.mkdir()
            (dist / "packages").symlink_to(redirected, target_is_directory=True)
            with self.assertRaisesRegex(ValueError, "symlink"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse(list(redirected.iterdir()))

    def test_incomplete_png_with_valid_header_cannot_be_published(self):
        with tempfile.TemporaryDirectory() as name:
            root = Path(name)
            icon = root / "damaged.png"
            icon.write_bytes((ROOT / "assets" / "xaiver-icon.png").read_bytes()[:33])
            archive, dist = self.fixture(root, icon=icon.read_bytes())
            with self.assertRaisesRegex(ValueError, "installer icon"):
                feed.stage_package(archive, dist, "a" * 40, "123", icon=icon)
            self.assertFalse((dist / "packages").exists())

    def test_reject_zip_compression_not_supported_by_the_windows_installer(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            with zipfile.ZipFile(archive) as package:
                files = {member: package.read(member) for member in package.namelist()}
            with zipfile.ZipFile(archive, "w", compression=zipfile.ZIP_BZIP2) as package:
                for member, contents in files.items():
                    package.writestr(member, contents)
            with self.assertRaisesRegex(ValueError, "compression"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())

    def test_windows_ci_runs_production_package_validation_before_upload(self):
        workflow = (ROOT / ".github" / "workflows" / "ci.yml").read_text()
        build_job = workflow.split("\n  dalamud-api15:\n", 1)[1].split("\n  windows-smoke:", 1)[0]
        validator = "python scripts/publish-plugin-feed.py --verify-only --archive"
        self.assertIn(validator, build_job)
        self.assertLess(build_job.index(validator), build_job.index("actions/upload-artifact"))

    def test_packaged_author_cannot_change_the_project_identity(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            self.replace_member(archive, "XaiverRotation.json", lambda raw:
                raw.replace(b'"Author": "Xaiver"', b'"Author": "Unexpected author"'))
            with self.assertRaisesRegex(ValueError, "author"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())

    def test_invalid_proof_output_does_not_strand_an_immutable_release(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            previous = (dist / "repo.json").read_bytes()
            invalid_proof = dist / "latest.json"
            invalid_proof.mkdir()
            with self.assertRaisesRegex(ValueError, "proof"):
                feed.stage_package(archive, dist, "a" * 40, "123")
            self.assertFalse((dist / "packages").exists())
            self.assertEqual((dist / "repo.json").read_bytes(), previous)
            invalid_proof.rmdir()
            self.assertTrue(feed.stage_package(archive, dist, "a" * 40, "123"))

    def test_stale_testing_release_fields_do_not_leak_into_the_stable_feed(self):
        with tempfile.TemporaryDirectory() as name:
            archive, dist = self.fixture(Path(name))
            self.replace_member(archive, "XaiverRotation.json", lambda raw:
                raw[:-1] + b',"TestingAssemblyVersion":"1.0.0.0","TestingDalamudApiLevel":15,"DownloadLinkTesting":"https://example.invalid/old.zip"}')
            self.assertTrue(feed.stage_package(archive, dist, "a" * 40, "123"))
            entry, = json.loads((dist / "repo.json").read_text())
            self.assertFalse({"TestingAssemblyVersion", "TestingDalamudApiLevel", "DownloadLinkTesting"} & entry.keys())

    def test_zip_must_contain_the_exact_project_license_when_verifying_release(self):
        with tempfile.TemporaryDirectory() as name:
            archive, _ = self.fixture(Path(name))
            with self.assertRaisesRegex(ValueError, "does not match the project license"):
                feed.verify_package(archive, license_path=ROOT / "LICENSE-MIT-XAIVER.txt")

    def test_release_license_comparison_accepts_windows_line_endings(self):
        with tempfile.TemporaryDirectory() as name:
            archive, _ = self.fixture(Path(name))
            license_path = ROOT / "LICENSE-MIT-XAIVER.txt"
            windows = license_path.read_bytes().replace(b"\r\n", b"\n").replace(b"\n", b"\r\n")
            self.replace_member(archive, "XaiverRotation-LICENSE.txt", lambda _: windows)
            manifest, _ = feed.verify_package(archive, license_path=license_path)
            self.assertEqual(manifest["Author"], "Xaiver")


    def test_release_requires_exact_third_party_notices_when_requested(self):
        with tempfile.TemporaryDirectory() as name:
            archive, _ = self.fixture(Path(name))
            notice = ROOT / "THIRD-PARTY-NOTICES.txt"
            with self.assertRaisesRegex(ValueError, "third-party notices"):
                feed.verify_package(archive, notices_path=notice)
            with zipfile.ZipFile(archive, "a") as package:
                package.writestr(feed.THIRD_PARTY_NOTICES, notice.read_bytes())
            manifest, _ = feed.verify_package(archive, notices_path=notice)
            self.assertEqual(manifest["Author"], "Xaiver")
