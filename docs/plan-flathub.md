# Lapin on Flathub: plan

Status: proposed (02.12.2026); nothing built. Origin: forum topic 331 asked for Lapin in Debian/Fedora and the Software Centres. Answered there: the distros' own repositories are not realistic now (they build from source with distro-packaged dependencies only; .NET 10 is not in Debian main; Rust crates; a volunteer maintainer is needed). **Flathub is the realistic path**: GNOME Software, KDE Discover and others show it. The owner wants it soon.

Sources: the Flathub pages "Requirements" and "Submission" (read 02.12.2026); the rest (runtimes, extensions, generators, metainfo, verification) is from knowledge and must be checked against docs.flathub.org when each stage starts.

## 1. What Flathub asks

- **Submission:** fork `flathub/flathub` (all branches), branch from `new-pr`, add the manifest (and files it needs), open a pull request **against `new-pr`** titled "Add <app id>", answer the volunteer reviewers, comment `bot, build` for a test build; on approval the app gets its own repository in the Flathub organisation (2FA required, invitation accepted within a week). Run `flatpak-builder-lint` first.
- **Build from source, no network during the build.** Every dependency is a source with a public URL and a checksum. Prebuilt binaries are not accepted in the PR; exceptions are case by case for well-known vendors and are not for us. `extra-data` is for non-redistributable software only (not our case: MIT). So **repackaging our `.deb` is out**; we build from source.
- **Runtime** must be on Flathub and the latest at submission; EOL runtimes are refused.
- **Permissions** minimal; where a portal covers the use, it is mandatory.
- **MetaInfo** valid, licence correct, English complete, kept upstream in our repo.
- **App id**: reverse DNS, 3 to 5 components, must equal the metainfo `<id>`. A domain id must be a domain the project controls, reachable over HTTPS; verification uses a token at `https://<domain>/.well-known/org.flathub.VerifiedApps.txt` (the "Verified" badge, set up in the app's page on flathub.org after login with GitHub).

## 2. Decisions to take

- **App id: `com.lapinbim.Lapin`** (domain lapinbim.com, which hosts the updates and the guide). The Tauri identifier today is `ro.ciuntucbimstudio.lapin` (macOS and Windows installs, and the updater, depend on it): leave it; the Flatpak build only needs the desktop file, icon and metainfo named `com.lapinbim.Lapin.*`. Tauri's `bundle.identifier` is used in the app's data folder, so a Flatpak install keeps its data under `~/.var/app/com.lapinbim.Lapin/` by itself, with no clash. Alternative `ro.ciuntucbimstudio.lapin` would also verify (the company site) but the project name belongs on lapinbim.com.
- **Runtime: `org.gnome.Platform//49`** (or the newest on Flathub then). It carries `webkit2gtk-4.1`, GTK3 and libsoup3, which Tauri 2 needs; `org.freedesktop.Platform` has no WebKitGTK. Pin the version at submission and keep up with its EOL (about one new runtime a year, a recurring chore).
- **.NET:** `org.freedesktop.Sdk.Extension.dotnet10` if Flathub carries it by then (check; .NET 9 and 10 are the pattern, the extension follows each release). The engine is published `--self-contained` today (`scripts/build-product.mjs`), which works inside the build; the runtime ends up in the app, so only the SDK is a build-time extension.
- **Rust:** `org.freedesktop.Sdk.Extension.rust-stable` plus `flatpak-cargo-generator.py` over `desktop/src-tauri/Cargo.lock` to produce `cargo-sources.json`.
- **Node/pnpm:** `org.freedesktop.Sdk.Extension.node22` (the CI uses Node 22) plus `flatpak-node-generator` for pnpm (it supports the pnpm lockfile; our `.npmrc` hoists `@tauri-apps/*`, to be tested). Output `node-sources.json`.
- **NuGet:** `flatpak-dotnet-generator` over `engine/Lapin.slnx` (all projects the `lapin` product publishes) to produce `nuget-sources.json`; then `dotnet publish` with `--source` pointing at the offline folder. Packages with native assets (`SQLitePCLRaw.bundle_e_sqlite3`, `Apache.Arrow`, `Speckle.Sdk`) must be in the list for the right RIDs (`linux-x64`, `linux-arm64`).
- **manifold** (booleans): `scripts/build-manifold.mjs` runs CMake and fetches manifold and its dependencies (Clipper2, TBB or nanobind-free C API, per its CMake `FetchContent`). Offline it must become a plain module in the manifest: manifold's tag as an `archive` source, each of its fetched dependencies as its own source, `-DFETCHCONTENT_SOURCE_DIR_<NAME>=` pointing at them, output `libmanifoldc.so` copied to `engine/native/<rid>/`. Needs a variant of the script (or flags) that takes sources from folders.
- **OIDN (the render denoiser):** `scripts/fetch-oidn.mjs` downloads Intel's prebuilt binaries: a prebuilt binary, which Flathub will not take. Options: (a) **ship Flathub without the denoiser** (the arm64 build already does, `docs/plan-arm64.md`; the UI greys "Denoise" with a reason) , (b) build OIDN from source as a module (needs ISPC and oneTBB, heavy; later). Start with (a). Also check that no other prebuilt binary is fetched at build time (fonts, textures, `ui/public`), and that every font and texture file has a licence line for the metainfo.
- **Edition:** only the public `lapin` product (`LAPIN_PRODUCT=lapin`); the premium modules are private repos and never go in a public Flathub build.

## 3. The Flatpak build in our repo

New files (names proposed): `deploy/flatpak/com.lapinbim.Lapin.yml` (the manifest), `deploy/flatpak/com.lapinbim.Lapin.metainfo.xml`, `com.lapinbim.Lapin.desktop`, the icon (an SVG or 512 px PNG at `hicolor/<size>/apps/com.lapinbim.Lapin.png`; today `desktop/src-tauri/icons` has only 128 px PNG, so a 256/512 one is made from the source art), `deploy/flatpak/README.md`. The Flathub repository keeps only the manifest and the generated sources, pointing at a tagged commit of lapin-pro by `git` source (`tag` and `commit`).

Build steps in the manifest (one module `lapin`): `pnpm install --offline`, the UI build for the product, `dotnet publish` of `Lapin.Host` plus the module folders into `resources/` as `scripts/build-product.mjs` does, `cargo build --release --offline` of the Tauri shell, then `install` of the binary, resources, desktop file, icon, metainfo and the MIME XML (`desktop/src-tauri/linux/lapin-project.xml`, the `.lapin` association). Simplest path: a Flatpak mode in `build-product.mjs` (flag `--flatpak`, no bundle step, `cargo` offline, output in `build/lapin/flatpak-root`), rather than rewriting the steps in YAML. The `version` is `0.1.<commit count>`, which needs the history: the manifest passes `LAPIN_VERSION` (a git source without history cannot count), so `build-product.mjs` must accept it from the environment.

**Metainfo:** `<id>com.lapinbim.Lapin</id>`, `metadata_license` CC0-1.0, `project_license` MIT (the bundled third-party parts listed in the description if any are not MIT), name, summary, description, `developer` (Ciuntuc BIM Studio, id `com.lapinbim`), URLs (homepage lapinbim.com, bugtracker the forum or GitHub, help = the guide, contact, vcs-browser), `<launchable type="desktop-id">`, categories Graphics; Engineering, keywords, `<provides><mediatype>` for `.lapin` and `.ifc`, **screenshots** (16:9, PNG, on a stable HTTPS URL: take them from the guide's scene runner `scripts/user-docs/scenes.mjs`, in light and dark), **releases** (one `<release>` per version with date and a few lines of notes, written from the commit subjects as for testers; kept up to date at every update), **OARS** content rating (`<content_rating type="oars-1.1"/>`: all none, except possibly "social-info" or "social-chat" none; the forum link and user-created extensions are not in-app chat), `<requires><display_length>` for the screen size and `<supports><control>` keyboard, mouse. Validated with `appstreamcli validate --strict` and `flatpak-builder-lint`.

**Permissions (`finish-args`):**
- `--share=ipc`, `--socket=wayland`, `--socket=fallback-x11`, `--device=dri` (WebKit and the 3D viewport).
- `--share=network` (the extension store, OpenStreetMap, the forum link, update-free but still online features, MCP/Atrium). The engine's WebSocket on 127.0.0.1 is inside the sandbox's own network namespace when `--share=network` is given and works either way.
- **Files:** prefer portals. Tauri's dialog plugin (rfd) uses the xdg-desktop-portal FileChooser when `GTK_USE_PORTAL=1` or inside a sandbox, so open/save need no static permission. Risks: the engine reads projects, DXF/IFC, textures and point clouds **by path** sent by the UI; a path from the portal is `/run/user/<uid>/doc/<id>/<file>` and works for the file chosen, but not for sibling files (xrefs, DXF with images, an IFC with external docs, "open the folder"). Plan: start with portals only, then ask for `--filesystem=xdg-documents` (and `xdg-download`) if the tests show broken sibling reads; `--filesystem=home` only as a last resort, with a justification in the PR (Flathub reviewers dislike it for apps that can use portals).
- `--socket=pulseaudio` only if sound is used (the app has none: leave out); `--talk-name=org.freedesktop.Notifications` if notifications exist; no `--talk-name` for the secret service unless the licence/keychain code uses it (check `lib.rs`).
- The Python scripting console (`python/lapinbim`) uses the host's Python; inside the sandbox it sees the runtime's Python only. State as a known limit, or add `python3` as a module later.
- Opening the forum and guide links: `shell.open` goes through the portal (`xdg-open`), fine.

**Updater off.** Flathub updates the app; the in-app Tauri updater must not run (it could not write the read-only `/app` anyway). Detect it with `std::env::var("FLATPAK_ID")` (set in every Flatpak) or the file `/.flatpak-info`. In `desktop/src-tauri/src/lib.rs` expose a command `is_flatpak` (or add the flag to the existing environment info the UI already reads); in `ui/src/app/updates.ts`, `checkForUpdates` returns at once when it is true, and the Help menu entry "Check for updates" is replaced by an item that says "Updated by Flathub" (strings in all languages of `ui/src/i18n`). Also drop the updater endpoints use and the `updates.json` capability when built for Flatpak if Tauri allows (not needed: unused code is harmless). The updater is not allowed to pop up at start: a test (vitest) with `isFlatpak` mocked.

## 4. Stages

| Stage | What | Effort |
|---|---|---|
| S0 | Owner's actions (§5): GitHub 2FA, accept the plan, id decision, DNS/HTTPS file for the verification | S |
| S1 | `--flatpak` mode in `build-product.mjs` (offline, `LAPIN_VERSION`, no OIDN download, manifold from given sources); `FLATPAK_ID` detection and updater off (UI + Tauri, i18n, test) | M |
| S2 | Metainfo, desktop file, icons (256/512), screenshots, release notes, OARS; `appstreamcli validate` and `desktop-file-validate` in CI | S |
| S3 | Manifest + generated sources (cargo, node, NuGet) + manifold module; builds locally with `flatpak-builder` in the OrbStack Linux machine (as `build-linux-docker.sh`); `deploy/flatpak/README.md` | L |
| S4 | Run and test inside the sandbox: file open/save by portal, sibling files, IFC/DXF import, 3D (DRI, WebKit with software fallback), engine start, the `.lapin` association, print/PDF export path; decide the final `--filesystem` list | M |
| S5 | aarch64: second CI job on `ubuntu-22.04-arm` and a `flatpak-builder --arch=aarch64` run (depends on the Linux arm64 work of `docs/plan-arm64.md`; Flathub builds both arches itself from the same manifest, so the manifest must build on aarch64: .NET RID `linux-arm64`, manifold built there, no OIDN) | M |
| S6 | `flatpak-builder-lint`, the PR to `flathub/flathub` (`new-pr`), review rounds, `bot, build`, merge, verification badge | M (mostly waiting) |
| S7 | Upkeep: a release flow: tag in lapin-pro, bump `tag`/`commit` and sources in the Flathub repo (a script `scripts/publish-flatpak.mjs` that regenerates the three source files and the `<release>` entry, opens the PR in the app's repo; Flathub's bot can open update PRs from a `flathub.json`/x-checker-data), runtime bumps yearly | M, then S per release |

A CI job (GitHub Actions, `flatpak/flatpak-github-actions` or the org.flatpak.Builder container) building the Flatpak on every tag keeps the manifest from rotting; it is S3's last item.

## 5. What the owner does himself

- GitHub: the account used for Flathub with **2FA on**; fork `flathub/flathub` and open the PR (or let Claude prepare the branch and he pushes: creating public repos and PRs to others' repos is refused to Claude); accept the invitation to the new `flathub/com.lapinbim.Lapin` repository within one week; later accept maintenance PRs.
- Domain: put the token file at `https://lapinbim.com/.well-known/org.flathub.VerifiedApps.txt` (the nginx of lapinbim.com, `../lapinbim-site/deploy`), then verify in the app's page on flathub.org (login with GitHub) once it is published.
- Approve the id `com.lapinbim.Lapin`, the "no denoiser on Flathub" choice, and the screenshots and text of the store page (English; Romanian strings for the metainfo can follow).
- Answer reviewers where a human choice is wanted (licence, permissions); Flathub reviews are by volunteers and can take days to weeks.
- Release notes per version stay his approval, as for testers.

## 6. Risks

- **Offline builds of three ecosystems at once** (NuGet, cargo, pnpm) plus manifold's CMake fetches: the largest part of the work, fragile at each dependency bump; the generated source files are big (thousands of entries) and need regenerating at every release.
- **Build time and size limits** on Flathub's builders (the .NET and Rust compile are heavy; Flathub has time limits per build, around several hours; the Rust build with LTO may need trimming).
- **.NET extension availability:** if `dotnet10` is not on Flathub when we submit, fall back to fetching the SDK as an `archive` source from Microsoft's public URL with a checksum (allowed as a source, not as an unverified binary download at build; reviewers may query it).
- **Prebuilt binaries:** OIDN, any prebuilt manifold, fonts, the committed `engine/native/*` libraries must not be used; reviewers check this. Python scripting limited by the sandbox.
- **File access:** engine reading by path vs portals (S4); a wrong choice means either broken features or a refused `--filesystem=home`.
- **WebKitGTK GPU/WebGL under the sandbox** varies by driver (the viewport is three.js); test on Intel, AMD and NVIDIA, Wayland and X11.
- Reviewers may refuse the **Verified** badge or ask to rename if the domain is not tied to the project: lapinbim.com is, so low risk.
- Two update channels (Flathub and our own for .deb/.AppImage/DMG): versions on Flathub lag releases by the review of each PR; say so on the downloads page.
- Maintenance burden: runtime EOL yearly, a Flathub PR per release.

## 7. Open questions

1. Is `com.lapinbim.Lapin` the id the owner wants (versus `ro.ciuntucbimstudio.lapin`)?
2. Accept shipping on Flathub **without the denoiser** at first?
3. Is `org.freedesktop.Sdk.Extension.dotnet10` on Flathub now (check at S3), and which GNOME runtime is current?
4. Does the owner prefer to submit as himself under his GitHub account, or an organisation account (Ciuntuc-BIM-Studio)? Flathub gives write access to the submitter.
5. Python scripting in the sandbox: accept the limit, or add a Python module?
6. Which of the 20-odd UI languages go in the metainfo (English required; Romanian first)?
7. Arrange the Linux arm64 build (`docs/plan-arm64.md`) first, or submit x86_64 only and add aarch64 after approval (Flathub allows `only-arches`)?
8. Does the premium **Lapin Pro** subscription ever sell through the Flatpak? If yes, the licence check and its network use need their own review; today only the open edition goes.
