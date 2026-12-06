# ARM64 builds: plan

Decided by the user on 30.11.2026 (decision 946): **Linux arm64 first, shipped without the denoiser; Windows on ARM stays on the x64 build under Windows' emulation.** macOS is already arm64 (`osx-arm64`, the main build). Status (06.12.2026, issue #168, decision 1330): A1–A3 built on the Lapin side (the rid map, `Lapin.Booleans`' arm64 default and manifold built on arm64, OIDN skipped where it has no release, the CI job on `ubuntu-22.04-arm` with the architectures chosen when run, `LAPIN_LINUX_ARCH=arm64 scripts/build-linux-docker.sh`, publish-update's `linux-aarch64-*` kinds and `…-Linux-arm64.*` downloads); the interface already falls back to the shader denoiser when the engine has no OIDN (`ui/src/viewport/oidn.ts`). Left: the site's download line (lapinbim-site), A4 (real hardware, first publish), and whether the engine's tests keep every golden number on arm64 (the CI job reports them without stopping the packages until a first run says).

## What has to change (checked on origin/main 3a091c0cc)

| Piece | Today | For Linux arm64 |
|---|---|---|
| .NET engine | `dotnet publish engine/src/Host/Lapin.Host -r <rid> --self-contained` with `-p:LapinNativeRid` | rid `linux-arm64`; .NET 10 supports it. NuGet natives: `SQLitePCLRaw.bundle_e_sqlite3` ships `linux-arm64`; `Apache.Arrow` and `Speckle.Sdk` are managed. |
| Rust triple → rid map | `scripts/build-product.mjs` ~line 74: `aarch64-apple-darwin`, `x86_64-apple-darwin`, `x86_64-pc-windows-msvc`, `x86_64-unknown-linux-gnu` | add `'aarch64-unknown-linux-gnu': 'linux-arm64'`; built natively on an arm64 runner (the script refuses cross builds other than Windows, which stays so). |
| manifold (booleans) | `engine/native/osx-arm64` and `win-x64` committed; Linux x64 built in CI by `scripts/build-manifold.mjs` | the script already names the rid from `arch()` (`linux-arm64`); check its CMake flags on aarch64 and cache it in CI as for x64. `Lapin.Booleans.csproj` lines 19–22 default to `linux-x64` on Linux when no rid is given: add an `arm64` branch (`RuntimeInformation.OSArchitecture`) so `dotnet test` on an arm64 machine finds the right library; line 32 (`LapinMakeManifold`, which builds manifold when it is missing) is limited to `linux-x64` on X64 and gets the arm64 case too. |
| OIDN (the render denoiser) | `engine/native/oidn.json` pins `osx-arm64`, `osx-x64`, `linux-x64`, `win-x64` from Intel's releases | **Intel ships no Linux arm64 binary**: the arm64 build ships **without it**. `Denoiser.Find` already returns null when it is missing; the interface must then hide or grey "Denoise" (`ui/src/viewport/denoise.ts`, `oidn.ts`) with a line saying why; `check-licenses.mjs` must accept a rid without an OIDN entry. Building OIDN from source for aarch64 (it has ARM support on its CPU device) is a later option. |
| Tauri | targets built per host triple; the bundle targets (deb, rpm, AppImage) in `desktop/src-tauri/tauri.conf.json` | the same targets on `aarch64-unknown-linux-gnu`; AppImage on arm64 needs the arm64 linuxdeploy/appimagetool, which Tauri 2 fetches for the host arch. The webkit2gtk packages are the same names on Ubuntu arm64. |
| CI | `.github/workflows/build-linux.yml`, job "Linux x64" on `ubuntu-22.04` | a second job on `ubuntu-22.04-arm` (GitHub's arm64 runner), the same steps, its own manifold cache key `manifold-linux-arm64-…`, artifact `<product>-linux-arm64`. `scripts/build-linux-docker.sh` gets a `--platform linux/arm64` variant (OrbStack runs it natively on the Mac). |
| Updates | `scripts/publish-update.mjs` KINDS: `linux-x86_64-appimage/deb/rpm`, downloads `…-Linux-x64.*` | add `linux-aarch64-appimage`, `linux-aarch64-deb`, `linux-aarch64-rpm` (the names Tauri's updater asks for: `{{target}}-{{arch}}-{{bundle_type}}`) and downloads `…-Linux-arm64.*`; recognise a package's arch from its file name (Tauri names them `_arm64.deb`, `.aarch64.rpm`, `_aarch64.AppImage`), never from the build machine. |
| Site | downloads page lists x64 only | an arm64 line beside Linux x64 (`lapinbim-site`), with "no denoiser in this build". |

## Windows on ARM

Stays on the **x64 build** under Windows 11's x64 emulation (Prism): the engine, manifold and OIDN are x64 and run there. A native `win-arm64` build would need manifold for ARM64 Windows (an `-A ARM64` variant of `build-manifold.mjs` with MSVC), OIDN (no ARM64 Windows binary either), a cargo-xwin ARM64 cross build and a machine to test on; not planned until a user asks.

## Testing

On **real hardware** before the first publish, not only in CI: a Raspberry Pi 5 (8 GB) or an Ampere/Graviton machine with a desktop, Ubuntu 22.04/24.04 arm64: install the .deb and the AppImage, open `modele/testLapin.lapin`, cut openings (manifold), save and reopen, render without the denoiser, update from the previous build. The engine's xUnit suite runs in the arm64 CI job (the golden hashes: `CurvedRevealTests` already compares x64 and arm64, decision 926).

## Stages

| Stage | Content | Effort |
|---|---|---|
| A1 | rid map, `Lapin.Booleans` default rid, manifold built on arm64, OIDN optional (licence check, the interface's Denoise off) | S |
| A2 | CI job on `ubuntu-22.04-arm`, the Docker variant, engine tests on arm64 | S |
| A3 | publish-update kinds and downloads for `linux-aarch64-*`, the site line | S |
| A4 | Testing on real hardware, the first published build | S |
| Later | OIDN built from source for aarch64; native Windows ARM64 | M each |
