#!/usr/bin/env bash
set -euo pipefail

# The Linux desktop app (.deb, .rpm and .AppImage) of one product, built on this
# machine in an Ubuntu 22.04 container: the same steps as the Build Linux
# workflow, for when Actions is not available. Needs Docker (OrbStack, Docker
# Desktop or Colima); on Apple Silicon the x64 container runs under emulation,
# so it is slower than Actions, while LAPIN_LINUX_ARCH=arm64 (issue #168) runs natively there.
#   scripts/build-linux-docker.sh [product] [ref]     (default: lapin, origin/main; the product is an id of products/ or a product
#   file's path, relative to this repository, of an edition kept in a sibling repository (../lapin-x/products/x.json); LAPIN_LINUX_ARCH=arm64 builds for arm64 (default x64), without the image denoiser; LAPIN_SKIP_TESTS=1 skips the engine's tests; LAPIN_LINUX_BUNDLES=deb,rpm leaves the AppImage out; LAPIN_VERSION sets the version; LAPIN_TAURI_VERBOSE=1 shows the bundlers' output)
# A product file's repository and the "external" folders it names (../<name>, beside this repository) are cloned
# beside it in the container at their checkouts' HEAD (committed work only), and each one's setup.mjs is run there.
# The packages land in build/<product id>-linux/ (build/<product>-linux-arm64/ for arm64). The toolchains, the packages'
# caches, Rust's target and manifold's library are kept in Docker volumes, so
# a second build is quicker. The build is of a clean clone of <ref>: what is
# not committed is not in it.

product="${1:-lapin}"
ref="${2:-origin/main}"
root="$(cd "$(dirname "$0")/.." && pwd)"
arch="${LAPIN_LINUX_ARCH:-x64}"
case "${arch}" in
  x64) platform=linux/amd64; suffix="" ;;
  arm64) platform=linux/arm64; suffix="-arm64" ;;
  *) echo "LAPIN_LINUX_ARCH is x64 or arm64, not ${arch}" >&2; exit 1 ;;
esac
rid="linux-${arch}"
image="lapin-linux-build${suffix}:22.04"
# The product's id, and the sibling repositories it needs (a product file's own, its "external" folders): name=git dir=commit.
product_id="${product}"
siblings=()
if [[ "${product}" == *.json ]]; then
  file="$(cd "${root}" && cd "$(dirname "${product}")" && pwd)/$(basename "${product}")"
  [ -f "${file}" ] || { echo "no product file ${product}" >&2; exit 1; }
  product_id="$(node -e 'console.log(JSON.parse(require("fs").readFileSync(process.argv[1], "utf8")).id)' "${file}")"
  rels="$(node -e 'const p = JSON.parse(require("fs").readFileSync(process.argv[1], "utf8")); console.log([process.argv[2], ...Object.values(p.external ?? {})].join("\n"))' "${file}" "${product}")"
  seen=" "
  while IFS= read -r rel; do
    [[ "${rel}" == ../* ]] || continue
    name="${rel#../}"; name="${name%%/*}"
    case "${seen}" in *" ${name} "*) continue ;; esac
    seen="${seen}${name} "
    dir="$(cd "${root}/.." && pwd)/${name}"
    [ -d "${dir}" ] || { echo "no ${dir} beside this repository (the product needs it)" >&2; exit 1; }
    siblings+=("${name}=$(cd "${dir}" && cd "$(git rev-parse --git-common-dir)" && pwd)=$(git -C "${dir}" rev-parse HEAD)")
  done <<< "${rels}"
fi
out="${root}/build/${product_id}-linux${suffix}"

command -v docker >/dev/null || { echo "no docker: install OrbStack (brew install --cask orbstack), Docker Desktop or Colima" >&2; exit 1; }
git -C "${root}" fetch -q origin || true
commit="$(git -C "${root}" rev-parse "${ref}")"
# The repository itself (in a linked worktree, .git is a file pointing to it).
gitdir="$(cd "${root}" && cd "$(git rev-parse --git-common-dir)" && pwd)"

docker build --platform "${platform}" -t "${image}" - <<'DOCKERFILE'
FROM ubuntu:22.04
ENV DEBIAN_FRONTEND=noninteractive
RUN apt-get update && apt-get install -y --no-install-recommends \
      ca-certificates curl git build-essential pkg-config file xz-utils \
      libwebkit2gtk-4.1-dev libgtk-3-dev libayatana-appindicator3-dev librsvg2-dev patchelf cmake libssl-dev \
      libicu70 \
 && rm -rf /var/lib/apt/lists/*
RUN curl -fsSL https://dot.net/v1/dotnet-install.sh -o /tmp/dotnet-install.sh \
 && bash /tmp/dotnet-install.sh --channel 10.0 --install-dir /usr/share/dotnet \
 && ln -s /usr/share/dotnet/dotnet /usr/local/bin/dotnet
RUN curl -fsSL https://deb.nodesource.com/setup_22.x | bash - && apt-get install -y nodejs && rm -rf /var/lib/apt/lists/* \
 && npm install -g corepack@latest && corepack enable
RUN curl -fsSL https://sh.rustup.rs | sh -s -- -y --profile minimal --default-toolchain stable
ENV PATH=/root/.cargo/bin:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1 COREPACK_ENABLE_DOWNLOAD_PROMPT=0
DOCKERFILE

mkdir -p "${out}"
mounts=()
names=""
for s in ${siblings[@]+"${siblings[@]}"}; do
  name="${s%%=*}"; rest="${s#*=}"
  mounts+=(-v "${rest%=*}:/siblings/${name}.git:ro")
  names="${names} ${name}=${rest##*=}"
  echo "▸ ${name} at $(git --git-dir "${rest%=*}" log --oneline -1 "${rest##*=}")"
done
docker run --rm --platform "${platform}" \
  -v "${gitdir}:/repo.git:ro" \
  ${mounts[@]+"${mounts[@]}"} \
  -v "${out}:/out" \
  -v lapin-linux-cargo:/root/.cargo/registry \
  -v "lapin-linux${suffix}-target:/target" \
  -v lapin-linux-pnpm:/root/.local/share/pnpm \
  -v lapin-linux-nuget:/root/.nuget/packages \
  -v "lapin-linux${suffix}-native:/native" \
  -e LAPIN_SKIP_TESTS="${LAPIN_SKIP_TESTS:-}" -e LAPIN_LINUX_BUNDLES="${LAPIN_LINUX_BUNDLES:-}" -e LAPIN_TAURI_VERBOSE="${LAPIN_TAURI_VERBOSE:-}" -e LAPIN_VERSION="${LAPIN_VERSION:-}" -e PRODUCT="${product}" -e PRODUCT_ID="${product_id}" -e SIBLINGS="${names}" -e RID="${rid}" -e COMMIT="${commit}" -e CI=true -e APPIMAGE_EXTRACT_AND_RUN=1 \
  "${image}" bash -euo pipefail -c '
    git config --global --add safe.directory "*"
    # Cloned as lapin-pro, so a sibling finds it where it looks (../lapin-pro).
    git clone -q /repo.git /lapin-pro && cd /lapin-pro && git checkout -q --detach "$COMMIT"
    echo "▸ $(git log --oneline -1)"
    for s in $SIBLINGS; do git clone -q "/siblings/${s%%=*}.git" "/${s%%=*}" && git -C "/${s%%=*}" checkout -q --detach "${s#*=}"; done
    ln -s /target desktop/src-tauri/target
    # The booleans: manifold built once, kept in a volume.
    if [ ! -f /native/libmanifoldc.so ]; then node scripts/build-manifold.mjs && cp "engine/native/$RID/libmanifoldc.so" /native/; fi
    mkdir -p "engine/native/$RID" && cp /native/libmanifoldc.so "engine/native/$RID/"
    pnpm install --frozen-lockfile
    for s in $SIBLINGS; do [ ! -f "/${s%%=*}/setup.mjs" ] || (cd "/${s%%=*}" && node setup.mjs); done
    dotnet build engine/Lapin.slnx -v q -nologo
    # LAPIN_SKIP_TESTS=1: only the packages (under x64 emulation on Apple Silicon some golden-bits tests differ).
    [ -n "${LAPIN_SKIP_TESTS:-}" ] || dotnet test engine/tests/Lapin.Engine.Tests -v q -nologo
    pnpm build:product "$PRODUCT"
    rm -f /out/*.deb /out/*.rpm /out/*.AppImage
    # The packages made (LAPIN_LINUX_BUNDLES may leave one out).
    for f in build/"$PRODUCT_ID"/bundle/deb/*.deb build/"$PRODUCT_ID"/bundle/rpm/*.rpm build/"$PRODUCT_ID"/bundle/appimage/*.AppImage; do [ -f "$f" ] && cp "$f" /out/; done
    ls -la /out
  '
echo "✓ ${out}"
