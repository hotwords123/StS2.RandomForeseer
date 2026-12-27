#!/usr/bin/env python3
"""Prepare and upload the multi-version Workshop package or check its review status."""

import argparse
import json
import shutil
import subprocess
import sys
from copy import deepcopy
from http.client import HTTPException
from pathlib import Path
from threading import Thread
from time import monotonic
from urllib.request import urlopen

from release_tools.common import (
    MOD_ID,
    Branch,
    Manifest,
    Version,
    artifact_child,
    branches,
    clean_output,
    command_main,
    main_root,
    notes,
    read_json,
    read_text,
    run,
    source_manifest,
    write_json,
)

Package = tuple[Manifest, Path]
UPLOADER_REPO = "BAKAOLC/STS2-WorkshopUploaderMod"
UPDATE_TIMEOUT = 5


def check_uploader(uploader: str) -> Version:
    # Older versions can make an existing item private on --full when visibility is omitted.
    banner = run(uploader, "--version", capture=True).stdout.strip()
    name, _, version = banner.partition(" ")
    current = Version(version) if name == "STS2-WorkshopUploader.Cli" else None
    if current is None or current < Version("0.2.3"):
        raise ValueError(f"Set uploaderPath to STS2-WorkshopUploader.Cli v0.2.3 or newer. Found: {banner}")
    return current


def upload_with_update_check(root: Path, upload: list[str], current: Version) -> None:
    warning = None

    def check_for_update() -> None:
        nonlocal warning
        url = f"https://raw.githubusercontent.com/{UPLOADER_REPO}/main/mod_manifest.json"
        try:
            with urlopen(url, timeout=UPDATE_TIMEOUT) as response:
                latest = Version(json.load(response)["version"])
        except (OSError, HTTPException, ValueError, KeyError, TypeError):
            warning = "Could not check for STS2-WorkshopUploader.Cli updates."
            return

        if latest > current:
            warning = (
                f"STS2-WorkshopUploader.Cli update available on main: {current.value} -> {latest.value}\n"
                f"          https://github.com/{UPLOADER_REPO}"
            )

    # Share the timeout with the upload. A stalled DNS lookup must not hold the process open.
    check = Thread(target=check_for_update, daemon=True)
    deadline = monotonic() + UPDATE_TIMEOUT
    check.start()
    try:
        run(*upload, cwd=root)
    finally:
        check.join(timeout=max(0, deadline - monotonic()))
        if check.is_alive():
            print("[warning] STS2-WorkshopUploader.Cli update check timed out.", file=sys.stderr)
        elif warning:
            print(f"[warning] {warning}", file=sys.stderr)


def select_packages(
    root: Path, config: dict[str, Branch], packages_root: Path
) -> tuple[list[Package], dict[str, str], dict[str, Manifest]]:
    manifests = {name: source_manifest(root, branch) for name, branch in config.items()}
    maximum = max(Version(manifest["version"]) for manifest in manifests.values())
    packages: list[Package] = []
    for directory in packages_root.iterdir():
        if not directory.is_dir() or Version(directory.name) > maximum:
            continue
        package = directory / MOD_ID
        manifest = read_json(package / f"{MOD_ID}.json")
        packages.append((manifest, package))

    selected: dict[str, Package] = {}
    mapping: dict[str, str] = {}
    for name, branch in config.items():
        compatible = [item for item in packages if Version(item[0]["min_game_version"]) <= Version(branch.game_version)]
        if not compatible:
            raise ValueError(f"No package supports {name} game v{branch.game_version}.")
        manifest, package = max(compatible, key=lambda item: Version(item[0]["version"]))
        selected[manifest["version"]] = (manifest, package)
        mapping[name] = manifest["version"]
        print(f"{name} game {branch.game_version} selects Mod {manifest['version']}")
    return (
        sorted(selected.values(), key=lambda item: Version(item[0]["version"])),
        mapping,
        manifests,
    )


def change_note(
    root: Path, uploader: str, branch_name: str, manifests: dict[str, Manifest], mapping: dict[str, str]
) -> str:
    targets = [branch_name] if branch_name != "both" else ["public", "public-beta"]
    sections = []
    for name in targets:
        version = manifests[name]["version"]
        if mapping[name] != version:
            raise ValueError(
                f"{name} expects Mod {version}, but its selected package is {mapping[name]}; build the prepared release first."
            )
        heading = f"## {name} — v{version}" if branch_name == "both" else f"## v{version}"
        sections.append(f"{heading}\n\n{notes(root, version)}")

    # Both branches share one Steam change note and one byte limit. Keep CLI warnings on stderr.
    result = subprocess.run(
        [uploader, "md2bb", "--max-utf8-bytes", "6000"],
        input="\n\n".join(sections),
        stdout=subprocess.PIPE,
        encoding="utf-8",
        cwd=root,
        check=False,
    )
    if result.returncode:
        raise RuntimeError(f"Workshop change note conversion failed ({result.returncode}).")
    note = result.stdout.strip()
    if not note:
        raise ValueError("Workshop change note conversion returned empty BBCode.")
    return note


def prepare(root: Path, workspace: Path, selected: list[Package], note: str, *, dry_run: bool) -> None:
    source = root / "workshop"
    metadata = read_json(source / "workshop.json")
    metadata["changeNote"] = note

    for language, filename in (
        ("english", "description.en.txt"),
        ("schinese", "description.txt"),
    ):
        metadata.setdefault("localized", {}).setdefault(language, {})["description"] = read_text(
            source / filename
        ).rstrip("\r\n")
    image = source / "image.png"
    if dry_run:
        print(f"Workspace: {workspace}\n{note}")
        return

    loader_dir = artifact_child(root, "artifacts/workshop-loader-build")
    clean_output(root, loader_dir)
    run(
        "dotnet",
        "build",
        str(root / "workshop/loader/RandomForeseer.WorkshopLoader.csproj"),
        "-c",
        "Release",
        "-o",
        str(loader_dir),
        cwd=root,
    )

    # Build first so a build failure does not destroy an already reviewed upload workspace.
    clean_output(root, workspace)
    content = workspace / "content"
    content.mkdir()
    shutil.copy2(loader_dir / "RandomForeseer.Loader.dll", content / f"{MOD_ID}.dll")
    shutil.copy2(loader_dir / "RandomForeseer.Loader.pdb", content / "RandomForeseer.Loader.pdb")
    shutil.copy2(
        root / "workshop/loader/THIRD_PARTY_NOTICES.md",
        content / "THIRD_PARTY_NOTICES.md",
    )
    composite = deepcopy(selected[-1][0])
    composite.update(
        has_pck=False,
        has_dll=True,
        min_game_version=min((item[0]["min_game_version"] for item in selected), key=Version),
        dependencies=deepcopy(selected[0][0].get("dependencies", [])),
    )
    write_json(content / f"{MOD_ID}.json", composite)

    variants = []
    for manifest, package in selected:
        relative = f"lib/{manifest['version']}"
        destination = content / relative
        destination.mkdir(parents=True)
        for filename in (
            f"{MOD_ID}.dll",
            f"{MOD_ID}.pdb",
            f"{MOD_ID}.pck",
            "build-info.txt",
        ):
            if (package / filename).is_file():
                shutil.copy2(package / filename, destination / filename)
        variants.append(
            {
                "modVersion": manifest["version"],
                "minGameVersion": manifest["min_game_version"],
                "directory": relative,
                "dependencies": manifest.get("dependencies", []),
            }
        )

    write_json(content / "mod-variants.manifest", {"schema": 1, "variants": variants})
    write_json(workspace / "workshop.json", metadata)
    shutil.copy2(image, workspace / "image.png")
    print(f"Workshop workspace prepared: {workspace}", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--branch", choices=["public", "public-beta", "both"])
    action.add_argument("--status", action="store_true", help="Check the review status of the upload workspace.")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--prepare-only", action="store_true")
    mode.add_argument("--skip-prepare", action="store_true")
    parser.add_argument(
        "--dry-run", action="store_true", help="Preview notes, or validate the upload with --skip-prepare."
    )
    args = parser.parse_args()
    if args.status and (args.prepare_only or args.skip_prepare or args.dry_run):
        parser.error("--prepare-only, --skip-prepare and --dry-run require --branch")

    root = main_root()
    local = read_json(root / "workshop/config.json")
    if (root / "workshop/config.local.json").is_file():
        local.update(read_json(root / "workshop/config.local.json"))

    workspace = artifact_child(root, local["workspaceDir"])
    uploader = str(root / local["uploaderPath"])
    current = check_uploader(uploader)
    target = ["-w", str(workspace), "-i", str(local["itemId"])]
    if args.status:
        result = run(uploader, "status", *target, cwd=root, check=False)
        raise SystemExit(result.returncode)

    config = branches(root)
    if not args.skip_prepare:
        packages_root = (root / local["packagesRoot"]).resolve()
        selected, mapping, manifests = select_packages(root, config, packages_root)
        note = change_note(root, uploader, args.branch, manifests, mapping)
        print(f"Change notes: {args.branch}; versions: {', '.join(item[0]['version'] for item in selected)}")
        prepare(root, workspace, selected, note, dry_run=args.dry_run)
        if args.prepare_only or args.dry_run:
            return
    else:
        manifests = {name: source_manifest(root, branch) for name, branch in config.items()}
        variants = read_json(workspace / "content/mod-variants.manifest")["variants"]
        mapping = {
            name: max(
                (item for item in variants if Version(item["minGameVersion"]) <= Version(branch.game_version)),
                key=lambda item: Version(item["modVersion"]),
            )["modVersion"]
            for name, branch in config.items()
        }
        expected = change_note(root, uploader, args.branch, manifests, mapping)
        if read_json(workspace / "workshop.json")["changeNote"] != expected:
            raise ValueError(
                f"Prepared changeNote differs from the expected BBCode for {args.branch}. "
                f"Run with --branch {args.branch} --prepare-only and review the workspace again."
            )
        print(f"Using reviewed workspace: {workspace}", flush=True)

    upload = [uploader, "upload", *target, "--full"]
    if args.dry_run:
        run(*upload, "--dry-run", cwd=root)
    else:
        upload_with_update_check(root, upload, current)


if __name__ == "__main__":
    command_main(main)
