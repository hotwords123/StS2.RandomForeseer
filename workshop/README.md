# Local release and Steam Workshop workflow

Release tooling and Workshop metadata are maintained on `main`. Each source branch owns its
manifest, CHANGELOG, and README version information. GitHub distributes individual version packages;
Workshop distributes the packages needed by both active game branches.

## Configuration

`workshop/branches.json` defines `public` and `public-beta`:

- `git_branch`: the local source branch for that game branch.
- `game_version`: the active game version and the API version used for its build.

The corresponding `RandomForeseer.json` supplies the Mod version, minimum supported game version,
and dependency requirements. The minimum supported game version may differ from the build API version.
Update this configuration when the active game branches change.

Configure local game paths and Godot in `local.props`. Archived game assemblies belong under
`Sts2ApiSignatureRoot/vX.Y.Z/data_sts2_windows_x86_64`. Builds require assemblies matching the configured
game version. GitHub publishing requires an authenticated `gh`.

Workshop preparation, upload and review queries use BAKAOLC's
[STS2-WorkshopUploader.Cli](https://github.com/BAKAOLC/STS2-WorkshopUploaderMod#companion-cli-sts2-workshopuploadercli)
and the .NET 9 runtime. Use [v0.2.3](https://github.com/BAKAOLC/STS2-WorkshopUploaderMod/commit/a918a7895ba25db0f1edf46ad1d4b50d1e96f392)
or newer. The script checks `--version` because older builds can make an existing item private
during a full update. Only live uploads require Steam running and signed in.

Point `uploaderPath` at `cli/STS2-WorkshopUploader.Cli.exe` in the installed uploader mod, or copy
the whole mod directory to the default `tools/STS2-WorkshopUploader/`. Keep the companion
`STS2-WorkshopUploader.dll` alongside the `cli/` directory. If Steamworks discovery fails, set
`STS2_DATA_DIR` to the game data directory containing `Steamworks.NET.dll`.

Workshop titles, descriptions, and image are under `workshop/`. The ignored `workshop/config.local.json`
overrides `workshop/config.json`. Remove or replace any old `uploaderPath` override. Set `itemId` to
the existing Workshop item, `workspaceDir` to the upload directory below `artifacts/`, and
`packagesRoot` to the retained version packages. Relative paths resolve from the main worktree.

## Prepare a release

Keep main checked out and use its tools. Preparation and release infer `--branch` from the current
Git branch when it matches the configuration; otherwise specify `public` or `public-beta` explicitly.
Workshop preparation and uploads require an explicit branch.

```powershell
uv run scripts/prepare-release.py --branch public --patch --dry-run
uv run scripts/prepare-release.py --branch public --patch --commit
```

Use `--major` or `--minor` for the corresponding version increment. `--sync` updates metadata for the
existing version. Preparation updates the source branch's manifest, dependency reference, README
version tables, and CHANGELOG heading. Dependency versions follow that branch's manifest.
The Chinese and English Workshop descriptions on main are synchronized with both branches.

Without `--commit`, review and commit the staged edits in each reported worktree. With `--commit`,
source metadata is committed on its source branch and Workshop descriptions on main. Main releases
combine those changes in one commit. Start with clean worktrees and finish one preparation before another.

## Publish a GitHub Release

```powershell
uv run scripts/release.py --branch public --dry-run
uv run scripts/release.py --branch public
```

The version comes from the source manifest. Release builds use the configured source branch and game API.
The tag identifies the source commit used for the package.

Standard packages are retained at `artifacts/packages/X.Y.Z/RandomForeseer/`, containing the manifest,
DLL, PDB, PCK, and `build-info.txt`. The release also produces these files under `artifacts/`:

- `RandomForeseer-vX.Y.Z.zip` and its `.sha256` checksum.
- `RandomForeseer-vX.Y.Z-notes.md`: release changes for Workshop.
- `RandomForeseer-vX.Y.Z-github-notes.md`: GitHub Release text.

Lower-version public releases include a bilingual notice identifying the public and public-beta game
versions and are not marked as GitHub's latest release. A version with a prerelease suffix is published
as a prerelease.

Use `--package-only` to build and retain local release artifacts. Use `--skip-build` to publish an
existing package. Version packages are immutable; an existing published version is reused rather than rebuilt.

## Publish a Workshop update

Workshop includes the highest compatible retained package for each active game version.
`--branch` selects the update notes. Keep the corresponding packages and `-notes.md` release
artifacts available through upload. Check the previous upload's review status before preparing
again, since preparation replaces the workspace and its saved upload hash.

```powershell
uv run scripts/workshop.py --branch public --dry-run
uv run scripts/workshop.py --branch public --prepare-only
uv run scripts/workshop.py --branch public --skip-prepare --dry-run
```

The first command previews package selection and BBCode without writing the workspace.
`--prepare-only` builds the workspace. Inspect the following before publishing.

- In `artifacts/workshop/workshop.json`, check both localized titles and descriptions, tags,
  dependencies and `changeNote`. Descriptions are already BBCode and are copied directly.
  The script combines the selected Markdown notes and runs `md2bb --max-utf8-bytes 6000` once
  on the whole update. If the CLI warns about truncation, check which changes made it into the note.
- Check `image.png`, the loader in `content/`, and the versions in `content/mod-variants.manifest`
  against the packages in `content/lib/`.
- The last command runs the CLI's `upload --full --dry-run` on that workspace without contacting Steam.
  Verify the item ID, `Full` mode, two localizations, preview, dependencies and final note.
  With `visibility` omitted, the preview should show `<unchanged>`.

Publish the reviewed workspace with the same branch.

```powershell
uv run scripts/workshop.py --branch public --skip-prepare
```

`--skip-prepare` recomputes the BBCode and rejects a mismatch before preview or upload. If the
workspace still contains Markdown notes, prepare and review it again. The script passes
`upload -w <workspace> -i <itemId> --full` to sync content and listing metadata together.
Running with just `--branch public` prepares and uploads immediately.

During a live upload the script checks the [upstream manifest](https://github.com/BAKAOLC/STS2-WorkshopUploaderMod/blob/main/mod_manifest.json)
in parallel, with a five-second timeout. After the uploader exits, it warns if a newer version
is on `main` or the check failed. The check leaves the upload result and local installation
unchanged. Upstream `main` can be ahead of the Steam Workshop release.

For a feature released on both branches:

1. Commit the implementation on main and backport it to the compatibility source branch.
2. Prepare and publish each branch's release.
3. Prepare with `--branch both --prepare-only` and preview with `--branch both --skip-prepare --dry-run`.
   Check that both versions' notes fit the shared byte limit.
4. Upload once with `--branch both --skip-prepare`.

See [Workshop variant distribution](../docs/workshop-variant-distribution.md) for package structure
and runtime version selection.

## Check Workshop review status

```powershell
uv run scripts/workshop.py --status
```

The script calls `status -w <workspace> -i <itemId>` with the configured item ID. The CLI queries
MegaCrit using the last uploaded content hash from `uploaded_content.txt`. If the hash is missing,
it hashes the current `content/` files, which must match the upload you want to check.

The script returns the CLI exit code. Expect `0` for approved, `1` for a local or argument error,
`2` for waiting, `3` for not approved,
`4` for an upload the service has not seen, or `5` if the service or its answer is unavailable.
