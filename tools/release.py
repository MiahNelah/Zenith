"""Prepares a release (docs/LIVRAISON.md). Run from the root of the repository.

  release.py prepare <owner/repo> <tag>                   checks the version, writes the addresses in the manifest and notes.md
  release.py repository <owner/repo> <tag> <zip> <output> writes the list that Dalamud reads
"""
import json
import re
import sys
import time
import zipfile
from pathlib import Path

MANIFEST = Path("src/Zenith.Plugin/Zenith.json")
PROJECT = Path("src/Zenith.Plugin/Zenith.Plugin.csproj")


def write(path, value):
    Path(path).write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def notes(version):
    text = Path("CHANGELOG.md").read_text(encoding="utf-8")
    found = re.search(rf"^## {re.escape(version)}[ \t]*\n(.*?)(?=^## |\Z)", text, re.S | re.M)
    if not found or not found[1].strip():
        sys.exit(f"CHANGELOG.md has no section for {version}")
    return found[1].strip()


def prepare(repo, tag):
    version = re.search(r"<Version>(.+?)</Version>", PROJECT.read_text(encoding="utf-8-sig"))[1]
    if tag != f"v{version}":
        sys.exit(f"The tag is {tag}, the version of the project is {version}")
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8-sig"))
    manifest["RepoUrl"] = f"https://github.com/{repo}"
    manifest["IconUrl"] = f"https://raw.githubusercontent.com/{repo}/{tag}/images/icon.png"
    manifest["Changelog"] = notes(version)
    write(MANIFEST, manifest)
    Path("notes.md").write_text(manifest["Changelog"] + "\n", encoding="utf-8")


def repository(repo, tag, package, output):
    with zipfile.ZipFile(package) as archive:
        names = {name.replace("\\", "/") for name in archive.namelist()}
        manifest = json.loads(archive.read("Zenith.json").decode("utf-8-sig"))
    missing = {"Zenith.dll", "Zenith.Core.dll", "KamiToolKit.dll", "LICENSE", "THIRD-PARTY-NOTICES.md"} - names
    if missing:
        sys.exit(f"Missing from the package: {', '.join(sorted(missing))}")
    if not f"v{manifest['AssemblyVersion']}".startswith(tag):
        sys.exit(f"The package is {manifest['AssemblyVersion']}, the tag is {tag}")
    link = f"https://github.com/{repo}/releases/download/{tag}/latest.zip"
    manifest |= {
        "IsHide": False,
        "IsTestingExclusive": False,
        "LastUpdate": int(time.time()),
        "DownloadLinkInstall": link,
        "DownloadLinkUpdate": link,
        "DownloadLinkTesting": link,
    }
    write(output, [manifest])


if __name__ == "__main__":
    {"prepare": prepare, "repository": repository}[sys.argv[1]](*sys.argv[2:])
