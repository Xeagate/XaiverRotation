import importlib.util
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

SCRIPT = Path(__file__).resolve().parents[2] / "scripts" / "publish-plugin-feed.py"
SPEC = importlib.util.spec_from_file_location("plugin_feed", SCRIPT)
feed = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(feed)


class PreviewDistribution(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.dist = self.root / "dist"
        self.dist.mkdir()
        self.index = self.dist / "repo.json"
        self.index.write_text(json.dumps([{"InternalName": "XaiverRotation", "AssemblyVersion": "0.1.6.0"}]))
        self.archive = self.root / "latest.zip"

    def package(self, version="0.1.7.0", api=15, dependency=True, extra=None, icon_bytes=None, icon_url=None, embed_icon=True, license_text=True, foreign_manifest_entry=False, foreign_runtime=False, display_name="Xaiver Rotation", author="Xaiver"):
        manifest = {"Author": author, "Name": display_name, "InternalName": "XaiverRotation", "AssemblyVersion": version,
                    "DalamudApiLevel": api, "Description": "Fixture"}
        if icon_url is not None:
            manifest["IconUrl"] = icon_url
        with zipfile.ZipFile(self.archive, "w") as z:
            z.writestr("XaiverRotation.json", json.dumps(manifest))
            if icon_bytes is not None:
                z.writestr("XaiverRotation-Icon.png", icon_bytes)
            libraries = {name + "/1.0.0": {"type": "project"} for name in ("XaiverRotation", "RotationEngine")}
            target = {key: {"runtime": {key.partition("/")[0] + ".dll": {}}} for key in libraries}
            target["XaiverRotation/1.0.0"]["dependencies"] = {"Tool" if foreign_runtime else "RotationEngine": "1.0.0"}
            if foreign_manifest_entry:
                libraries["Tool/1.0.0"] = {"type": "package"}
            z.writestr("XaiverRotation.deps.json", json.dumps({"libraries": libraries, "targets": {"net10.0": target}}))
            if license_text:
                z.writestr("XaiverRotation-LICENSE.txt", b"Fixture license")
            for member in ["XaiverRotation.dll"] + (["RotationEngine.dll"] if dependency else []):
                payload = b"fixture"
                if member == "XaiverRotation.dll" and embed_icon and icon_bytes:
                    payload += icon_bytes
                z.writestr(member, payload)
            if extra:
                z.writestr(extra, b"invalid")

    def stage(self):
        return feed.stage_package(self.archive, self.dist, "a" * 40, "123")

    def test_reject_display_name_mismatch_without_publishing(self):
        previous = self.index.read_bytes()
        self.package(display_name="Xaiver")
        with self.assertRaisesRegex(ValueError, "display name"):
            self.stage()
        self.assertEqual(self.index.read_bytes(), previous)
        self.assertFalse((self.dist / "packages").exists())

    def test_publish_newer_and_pin_versioned_url(self):
        self.package()
        self.assertTrue(self.stage())
        index, = json.loads(self.index.read_text())
        out = self.dist / "packages" / "0.1.7.0" / "XaiverRotation.zip"
        self.assertEqual(out.read_bytes(), self.archive.read_bytes())
        self.assertTrue(index["DownloadLinkUpdate"].endswith("/0.1.7.0/XaiverRotation.zip"))
        self.assertEqual(index["DownloadLinkUpdate"], index["DownloadLinkInstall"])
        proof = json.loads((self.dist / "latest.json").read_text())
        self.assertEqual(proof["sha256"], hashlib.sha256(out.read_bytes()).hexdigest())
        self.assertFalse(self.stage())

    def test_maintenance_attribution_preserves_brand_and_original_versions(self):
        previous = self.index.read_bytes()
        new_author = "Xaiver｜Maintained by Xiaoye"
        for version, author in (("0.1.431.0", new_author), ("0.1.432.0", "Xaiver"),
                                ("0.1.432.0", "Xiaoye"), ("0.1.432.0", "Xaiver | Maintained by Xiaoye")):
            with self.subTest(version=version, author=author):
                self.package(version=version, author=author)
                with self.assertRaisesRegex(ValueError, "author"):
                    self.stage()
                self.assertEqual(self.index.read_bytes(), previous)
                self.assertFalse((self.dist / "packages").exists())
        self.package(version="0.1.431.0")
        self.assertEqual(feed.verify_package(self.archive)[0]["Author"], "Xaiver")
        self.package(version="0.1.432.0", author=new_author)
        self.assertTrue(self.stage())
        entry, = json.loads(self.index.read_text())
        self.assertEqual(entry["Author"], new_author)
        self.assertEqual(entry["Name"], "Xaiver Rotation")
        self.assertEqual(entry["InternalName"], "XaiverRotation")
        self.assertEqual(entry["AssemblyVersion"], "0.1.432.0")
        self.assertTrue(entry["DownloadLinkInstall"].endswith("/0.1.432.0/XaiverRotation.zip"))

    def test_publish_icon_alongside_the_versioned_package(self):
        icon = SCRIPT.parent.parent / "assets" / "xaiver-icon.png"
        url = "https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/packages/0.1.7.0/icon.png"
        self.package(icon_bytes=icon.read_bytes(), icon_url=url)
        self.assertTrue(feed.stage_package(self.archive, self.dist, "a" * 40, "123", icon=icon))
        index, = json.loads(self.index.read_text())
        out = self.dist / "packages" / "0.1.7.0" / "icon.png"
        self.assertEqual(out.read_bytes(), icon.read_bytes())
        self.assertEqual(index["IconUrl"], index["DownloadLinkInstall"].rsplit("/", 1)[0] + "/icon.png")
        proof = json.loads((self.dist / "latest.json").read_text())
        self.assertEqual(proof["iconSha256"], hashlib.sha256(out.read_bytes()).hexdigest())

    def test_reject_mismatched_installed_icon_and_preserve_feed(self):
        icon = SCRIPT.parent.parent / "assets" / "xaiver-icon.png"
        original = self.index.read_bytes()
        url = "https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/packages/0.1.7.0/icon.png"
        for payload, manifest_url in [
            (None, url), (b"wrong image", url), (icon.read_bytes(), url.replace("0.1.7.0", "0.1.6.0"))
        ]:
            with self.subTest(has_icon=payload is not None, url=manifest_url):
                self.package(icon_bytes=payload, icon_url=manifest_url)
                with self.assertRaises(ValueError):
                    feed.stage_package(self.archive, self.dist, "a" * 40, "123", icon=icon)
                self.assertEqual(self.index.read_bytes(), original)
                self.assertFalse((self.dist / "packages").exists())

    def test_reject_missing_embedded_brand_art(self):
        icon = SCRIPT.parent.parent / "assets" / "xaiver-icon.png"
        url = "https://raw.githubusercontent.com/Xeagate/XaiverRotation/plugin-dist/packages/0.1.7.0/icon.png"
        self.package(icon_bytes=icon.read_bytes(), icon_url=url, embed_icon=False)
        with self.assertRaisesRegex(ValueError, "embedded branding"):
            feed.stage_package(self.archive, self.dist, "a" * 40, "123", icon=icon)
        self.assertFalse((self.dist / "packages").exists())

    def test_bad_icon_does_not_change_the_feed(self):
        self.package()
        original = self.index.read_bytes()
        invalid = self.root / "not-an-icon.png"
        invalid.write_bytes(b"Not a real icon")
        with self.assertRaises(ValueError):
            feed.stage_package(self.archive, self.dist, "a" * 40, "123", icon=invalid)
        self.assertEqual(self.index.read_bytes(), original)
        self.assertFalse((self.dist / "packages").exists())

    def test_never_downgrade(self):
        self.package(version="0.1.5.9")
        self.assertFalse(self.stage())
        self.assertFalse((self.dist / "packages").exists())

    def test_reject_invalid_inputs_without_changing_destination(self):
        original = self.index.read_bytes()
        for args in [
            {"api": 16}, {"dependency": False}, {"version": "bad"}, {"extra": "../oops"},
            {"extra": "Tool.dll"}, {"extra": "rotationengine.dll"}, {"license_text": False},
            {"foreign_manifest_entry": True}, {"foreign_runtime": True},
        ]:
            with self.subTest(args=args):
                self.package(**args)
                with self.assertRaises(ValueError):
                    self.stage()
                self.assertEqual(self.index.read_bytes(), original)
                self.assertFalse((self.dist / "packages").exists())


if __name__ == "__main__":
    unittest.main()
