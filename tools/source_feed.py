#!/usr/bin/env python3
"""Build Solderline's (DeviceForge) sideloading source feed (AltStore source format, version 2).

Installers such as SideStore, AltStore, LiveContainer, Feather and ESign read this file to list
the game and install or update it from the GitHub release downloads. The feed is generated from
the releases actually published on GitHub, so every version listed has a real download, size and
SHA-256 (taken from that release's SHA256SUMS.txt).

    python source_feed.py            print the feed
    python source_feed.py --write    write it to source/device-forge.json

release.py calls write_feed() after each release and commits the result.

The feed only works for installers when the repository is PUBLIC: on a private repository the raw
feed URL and the release download links need a GitHub sign-in, which iPhone installers do not have.
release.py and the Release workflow skip the feed on a private repository (see docs/RELEASING.md).
The app icon is read from source/icon.png (a 1024 x 1024 PNG) in the repository: add it before
making the repository public.
"""
from __future__ import annotations

import argparse
import json
import subprocess
import sys
from pathlib import Path

REPO = "wacns/device-forge"
REPO_ROOT = Path(__file__).resolve().parent.parent
FEED_PATH = REPO_ROOT / "source" / "device-forge.json"
RAW = f"https://raw.githubusercontent.com/{REPO}/main"
FEED_URL = f"{RAW}/source/device-forge.json"

NAME = "Solderline"
BUNDLE_ID = "com.wacns.deviceforge"
# Every release from the first one uses this bundle id.
FIRST_LISTED = (0, 0, 0)
VERSIONS_LISTED = 10
TINT = "#FFB02E"   # Theme.Amber
MIN_OS = "16.0"    # IosExport.MinimumIos

SUBTITLE = "Design pocket devices, launch them, beat the rival makers"
DESCRIPTION = (
    "Run a young hardware company from the year 2000 onward. Design pocket devices part by part on "
    "a circuit board, balancing heat, power and cost; research new components; launch, price and "
    "sell your designs; negotiate the offers that come in; and outbuild the rival makers year after "
    "year.\n\n"
    "An original tycoon game, played in landscape. No purchases, no ads, no account: progress is "
    "saved on the device.\n\n"
    "Released in small steps; every version is listed on GitHub with its changes and checksums."
)


def gh(*args: str) -> str:
    result = subprocess.run(["gh", *args], capture_output=True, text=True, encoding="utf-8")
    if result.returncode != 0:
        raise RuntimeError("gh " + " ".join(args) + " failed: " + result.stderr.strip())
    return result.stdout


def parse_version(tag: str):
    try:
        return tuple(int(p) for p in tag.lstrip("v").split("."))
    except ValueError:
        return None


def release_entries() -> list[dict]:
    """Published releases with an iOS download, newest first."""
    listed = json.loads(gh("release", "list", "--repo", REPO, "--limit", "100", "--json", "tagName,isDraft"))
    tags = [r["tagName"] for r in listed if not r["isDraft"]]
    entries = []
    for tag in tags:
        version = parse_version(tag)
        if version is None or version < FIRST_LISTED:
            continue
        info = json.loads(gh("release", "view", tag, "--repo", REPO, "--json", "tagName,publishedAt,assets,body"))
        ipa = next((a for a in info["assets"] if a["name"].endswith("-ios-unsigned.ipa")), None)
        sums = next((a for a in info["assets"] if a["name"] == "SHA256SUMS.txt"), None)
        if ipa is None or sums is None:
            continue
        sha256 = None
        text = gh("release", "download", tag, "--repo", REPO, "--pattern", "SHA256SUMS.txt", "--output", "-")
        for line in text.splitlines():
            parts = line.split()
            if len(parts) == 2 and parts[1].lstrip("*") == ipa["name"]:
                sha256 = parts[0].lower()
        if not sha256:
            continue
        entries.append({
            "tag": tag,
            "version": ".".join(str(p) for p in version),
            "build": str(version[0] * 10000 + version[1] * 100 + version[2]),
            "date": info["publishedAt"],
            "notes": summary(info.get("body") or ""),
            "url": f"https://github.com/{REPO}/releases/download/{tag}/{ipa['name']}",
            "size": int(ipa["size"]),
            "sha256": sha256,
        })
    entries.sort(key=lambda e: parse_version(e["tag"]), reverse=True)
    return entries[:VERSIONS_LISTED]


def summary(body: str) -> str:
    """The release's own changes: the release notes up to the download table."""
    keep = []
    for line in body.splitlines():
        if line.startswith("## Downloads") or line.startswith("| File"):
            break
        keep.append(line)
    text = "\n".join(keep).strip()
    return text[:4000] if text else "See the release notes on GitHub."


def build_feed(entries: list[dict]) -> dict:
    if not entries:
        raise RuntimeError("no published release has an iOS download to list")
    latest = entries[0]
    icon = f"{RAW}/source/icon.png"
    if not (REPO_ROOT / "source" / "icon.png").exists():
        print("WARNING: source/icon.png does not exist yet; installers will show no icon", file=sys.stderr)
    # Landscape screenshots committed as source/screenshots/*.png, if any.
    shots = sorted((REPO_ROOT / "source" / "screenshots").glob("*.png")) if (REPO_ROOT / "source" / "screenshots").is_dir() else []
    screenshots = [f"{RAW}/source/screenshots/{p.name}" for p in shots]
    app = {
        "name": NAME,
        "bundleIdentifier": BUNDLE_ID,
        "developerName": "wacns",
        "subtitle": SUBTITLE,
        "localizedDescription": DESCRIPTION,
        "iconURL": icon,
        "tintColor": TINT,
        "category": "games",
        "screenshots": screenshots,
        "versions": [
            {
                "version": e["version"],
                "buildVersion": e["build"],
                "date": e["date"],
                "localizedDescription": e["notes"],
                "downloadURL": e["url"],
                "size": e["size"],
                "sha256": e["sha256"],
                "minOSVersion": MIN_OS,
            }
            for e in entries
        ],
        "appPermissions": {"entitlements": [], "privacy": {}},
        # Older installers (and some forks) read only these top-level fields.
        "version": latest["version"],
        "versionDate": latest["date"],
        "versionDescription": latest["notes"],
        "downloadURL": latest["url"],
        "size": latest["size"],
        "sha256": latest["sha256"],
        "minOSVersion": MIN_OS,
    }
    feed = {
        "name": NAME,
        "identifier": BUNDLE_ID + ".source",
        "subtitle": SUBTITLE,
        "description": DESCRIPTION,
        "iconURL": icon,
        "website": f"https://github.com/{REPO}",
        "sourceURL": FEED_URL,
        "tintColor": TINT,
        "featuredApps": [BUNDLE_ID],
        "apps": [app],
        "news": [],
    }
    if screenshots:
        feed["headerURL"] = screenshots[0]
    return feed


def render(feed: dict) -> str:
    return json.dumps(feed, indent=2, ensure_ascii=False) + "\n"


def write_feed() -> Path:
    FEED_PATH.parent.mkdir(parents=True, exist_ok=True)
    FEED_PATH.write_text(render(build_feed(release_entries())), encoding="utf-8", newline="\n")
    return FEED_PATH


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--write", action="store_true", help="write the feed file instead of printing it")
    args = parser.parse_args()
    if args.write:
        print(write_feed())
    else:
        sys.stdout.write(render(build_feed(release_entries())))
    return 0


if __name__ == "__main__":
    sys.exit(main())
