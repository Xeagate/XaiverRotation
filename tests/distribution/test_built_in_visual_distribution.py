"""No network, no public feed: exact package/source acceptance and adversarial paths."""
from pathlib import Path
import hashlib
import json
import stat
import subprocess
import tempfile
import unittest
import zipfile

import test_plugin_feed
feed = test_plugin_feed.feed

ROOT = Path(__file__).resolve().parents[2]


class BuiltInVisualDistribution(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.archive = self.root / "windows.zip"
        self.canonical = self.root / "canonical.zip"
        self.dist = self.root / "dist"
        self.dist.mkdir()
        self.index = self.dist / "repo.json"
        self.index.write_text(json.dumps([{"InternalName":"XaiverRotation", "AssemblyVersion":"0.1.460.0"}]))
        self.checkout = self.root / "source"
        self.checkout.mkdir()
        required = frozenset(feed.BUILT_IN_ASSETS.values()) | {
            "LICENSE", "LICENSE-MIT-XAIVER.txt", "THIRD-PARTY-NOTICES.txt", "src/DalamudPlugin/XaiverBuiltInVisuals.cs",
            "src/DalamudPlugin/XaiverRotation.Dalamud.csproj",
            "scripts/publish-plugin-feed.py", ".github/workflows/ci.yml"}
        for name in required:
            p = self.checkout / name
            p.parent.mkdir(parents=True, exist_ok=True)
            p.write_bytes((ROOT / name).read_bytes())
        subprocess.run(["git", "init", "-q", str(self.checkout)], check=True)
        self.git("add", "-A")
        self.git("-c", "user.name=Fixture", "-c", "user.email=fixture@invalid", "commit", "-qm", "Source fixture")
        self.commit = self.git("rev-parse", "HEAD").decode().strip()
        self.source = self.root / feed.SOURCE_NAME
        self.source.write_bytes(self.git("archive", "--format=zip", self.commit))
        fixture = test_plugin_feed.PreviewDistribution()
        fixture.setUp()
        self.addCleanup(fixture.doCleanups)
        fixture.package(version="0.1.461.0", author="Xaiver｜Maintained by Xiaoye")
        with zipfile.ZipFile(fixture.archive) as package:
            self.members = {name:package.read(name) for name in package.namelist()}
        self.members["XaiverRotation-LICENSE.txt"] = (ROOT / "LICENSE-MIT-XAIVER.txt").read_bytes()
        self.members[feed.THIRD_PARTY_NOTICES] = (ROOT / "THIRD-PARTY-NOTICES.txt").read_bytes()
        md = json.loads(self.members["XaiverRotation.json"])
        md["Description"] += " " + feed.source_url("Xeagate/XaiverRotation", "0.1.461.0")
        self.members["XaiverRotation.json"] = json.dumps(md).encode()
        self.members.update({name:(ROOT / path).read_bytes() for name,path in feed.BUILT_IN_ASSETS.items()})

    def git(self, *args):
        return subprocess.check_output(["git", "-C", str(self.checkout), *args])

    def build(self, members=None, extras=(), windows=True):
        with zipfile.ZipFile(self.archive, "w", compression=zipfile.ZIP_DEFLATED) as z:
            for name, payload in (self.members if members is None else members).items():
                z.writestr(name.replace("/", "\\") if windows else name, payload)
            for name, payload in extras:
                z.writestr(name, payload)
        return feed.canonicalize_windows_package(self.archive,self.canonical)

    def stage(self, source=True):
        return feed.stage_package(self.canonical,self.dist,self.commit,"123",source_root=self.checkout,
            license_path=self.checkout/"LICENSE-MIT-XAIVER.txt",notices_path=self.checkout/"THIRD-PARTY-NOTICES.txt",
            corresponding_source=self.source if source else None)

    def assert_unmodified(self):
        self.assertEqual(json.loads(self.index.read_text())[0]["AssemblyVersion"],"0.1.460.0")
        self.assertFalse((self.dist/"packages").exists())

    def test_exact_assets_canonicalized_and_corresponding_source_staged_together(self):
        self.build()
        with zipfile.ZipFile(self.canonical) as z:
            self.assertEqual(set(z.namelist()),set(self.members))
            self.assertEqual({n:z.read(n) for n in z.namelist()},self.members)
        self.assertTrue(self.stage())
        p=self.dist/"packages"/"0.1.461.0"
        self.assertEqual((p/feed.SOURCE_NAME).read_bytes(),self.source.read_bytes())
        proof=json.loads((self.dist/"latest.json").read_text())
        self.assertEqual(proof["sourceArchiveSha256"],hashlib.sha256(self.source.read_bytes()).hexdigest())
        self.assertEqual(proof["license"],"AGPL-3.0-only")
        self.assertTrue(proof["sourceArchiveUrl"].endswith("/0.1.461.0/"+feed.SOURCE_NAME))

    def test_bad_paths_and_case_collisions_rejected(self):
        for path in ("../bad","/bad","C:\\bad","VisualAssets/../bad","VisualAssets//bad",
                     "VisualAssets/./bad","VisualAssets\\CountdownFlare/bad","xaiverrotation.dll",
                     "VisualAssets/CountdownFlare/Cinzel-Black.ttf","fake.dll","folder/"):
            with self.subTest(path=path),self.assertRaises(ValueError):
                self.build(extras=[(path,b"bad")])
            self.assertFalse(self.canonical.exists())
        self.assert_unmodified()

    def test_symlink_and_unsupported_compression_rejected(self):
        for kind, compression in ((stat.S_IFLNK,zipfile.ZIP_DEFLATED),(stat.S_IFREG,zipfile.ZIP_BZIP2)):
            members = self.members.copy(); target = "VisualAssets/CountdownFlare/Cinzel-Black.ttf"
            value = members.pop(target)
            item=zipfile.ZipInfo(target); item.create_system=3
            item.external_attr=(kind|0o644)<<16; item.compress_type=compression
            with self.subTest(kind=kind,compression=compression), self.assertRaises(ValueError):
                self.build(members,[(item,value)],windows=False)
            self.assertFalse(self.canonical.exists())
        self.assert_unmodified()

    def test_missing_any_new_asset_rejected(self):
        for name in feed.BUILT_IN_ASSETS:
            with self.subTest(name=name), self.assertRaises(ValueError):
                self.build({n:b for n,b in self.members.items() if n!=name})
            self.assertFalse(self.canonical.exists())
        self.assert_unmodified()

    def test_stripped_all_assets_rejected_for_combined_checkout(self):
        self.build({n:b for n,b in self.members.items() if n not in feed.BUILT_IN_ASSETS})
        with self.assertRaisesRegex(ValueError,"Combined source checkout"):
            self.stage(False)
        self.assert_unmodified()

    def test_asset_bytes_cannot_be_changed(self):
        self.build({**self.members,"VisualAssets/CountdownFlare/Cinzel-Black.ttf":b"wrong"})
        with self.assertRaisesRegex(ValueError,"does not match source"):
            self.stage()
        self.assert_unmodified()

    def test_manifest_requires_versioned_corresponding_source_link(self):
        md=json.loads(self.members["XaiverRotation.json"]); md["Description"]="No source"
        self.build({**self.members,"XaiverRotation.json":json.dumps(md).encode()})
        with self.assertRaisesRegex(ValueError,"exact corresponding source"):
            self.stage()
        self.assert_unmodified()

    def test_no_source_or_wrong_source_rejected_before_feed(self):
        self.build()
        with self.assertRaisesRegex(ValueError,"complete corresponding source"):
            self.stage(False)
        self.assert_unmodified()
        self.source.write_bytes(b"not the git archive")
        with self.assertRaisesRegex(ValueError,"exact release commit"):
            self.stage()
        self.assert_unmodified()

    def test_modified_checkout_rejected(self):
        self.build()
        with (self.checkout/"scripts/publish-plugin-feed.py").open("ab") as f: f.write(b"\n#changed")
        with self.assertRaisesRegex(ValueError,"modified tracked"):
            self.stage()
        self.assert_unmodified()

    def test_source_destination_cannot_be_overwritten(self):
        self.build()
        path=self.dist/"packages"/"0.1.461.0"; path.mkdir(parents=True)
        (path/feed.SOURCE_NAME).write_bytes(b"immutable")
        with self.assertRaisesRegex(ValueError,"immutable corresponding source"):
            self.stage()
        self.assertEqual((path/feed.SOURCE_NAME).read_bytes(),b"immutable")
        self.assertEqual(json.loads(self.index.read_text())[0]["AssemblyVersion"],"0.1.460.0")
        self.assertFalse((path/"XaiverRotation.zip").exists())
