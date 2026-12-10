#!/usr/bin/env bash
# The usage counter's local test (decision 2580): throwaway nginx:1.27-alpine containers with deploy/web/usage's
# nginx.conf and njs, and the fixtures in test/ (lapinbim.conf's and default.conf's locations). Needs Docker and node.
# Touches no server. Cleans up after itself, on failure too.
#
#   deploy/web/usage/test.sh                 # the fixtures
#   USAGE_REAL_CONF=<dir> deploy/web/usage/test.sh
#                                            # also `nginx -t` on copies of the server's lapinbim.conf, default.conf and
#                                            # *.inc in <dir>, each with the include line added (never the live files)
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
IMAGE="nginx:1.27-alpine"
WORK="$(mktemp -d "${TMPDIR:-/tmp}/lapin-usage-test.XXXXXX")"
NAMES=()
FAILS=0

cleanup() {
    for n in "${NAMES[@]:-}"; do [ -n "$n" ] && docker rm -f "$n" >/dev/null 2>&1 || true; done
    rm -rf "$WORK"
}
trap cleanup EXIT

pass() { printf '  ok    %s\n' "$1"; }
fail() { printf '  FAIL  %s\n' "$1"; [ $# -gt 1 ] && printf '        %s\n' "$2"; FAILS=$((FAILS + 1)); }
check() { # check <name> <expected> <actual>
    if [ "$2" = "$3" ]; then pass "$1"; else fail "$1" "expected [$2], got [$3]"; fi
}

# ── The served files ────────────────────────────────────────────────────────────────────────────────────────────
SRV="$WORK/srv"
mkdir -p "$SRV/html/web" "$SRV/html/docs/ro" "$SRV/html/docs/shots" "$SRV/lapinbim/ro" "$SRV/lapinbim/assets" \
    "$SRV/downloads/lapin" "$SRV/downloads/lapin-update"
echo '<!doctype html><title>web</title>' > "$SRV/html/web/index.html"
echo 'console.log(1)' > "$SRV/html/web/app.js"
echo '<!doctype html><title>docs</title>' > "$SRV/html/docs/index.html"
echo '<!doctype html><title>walls</title>' > "$SRV/html/docs/walls.html"
echo '<!doctype html><title>ro</title>' > "$SRV/html/docs/ro/index.html"
echo 'png' > "$SRV/html/docs/shots/a.png"
echo '<!doctype html><title>site</title>' > "$SRV/lapinbim/index.html"
echo '<!doctype html><title>ro</title>' > "$SRV/lapinbim/ro/index.html"
echo 'body{}' > "$SRV/lapinbim/assets/site.css"
head -c 200000 /dev/zero > "$SRV/downloads/lapin/Lapin_0.1.1_aarch64.dmg"
head -c 1000 /dev/zero > "$SRV/downloads/lapin/Lapin_0.1.1_x64-setup.exe"
echo 'sums' > "$SRV/downloads/lapin/SHA256SUMS.txt"
for t in darwin-aarch64-app windows-x86_64-nsis linux-x86_64-deb linux-x86_64-appimage; do
    echo '{"version":"0.1.1"}' > "$SRV/downloads/lapin-update/$t.json"
done
chmod -R a+rX "$SRV"

# conf.d as the server has it: the fixtures, and the counter in njs/. $1 = with a salt (1) or not (0).
make_confd() {
    local d="$WORK/confd-$2"
    mkdir -p "$d/njs"
    cp "$HERE/test/default.conf" "$HERE/test/lapinbim.conf" "$d/"
    cp "$HERE/njs/usage.js" "$HERE/njs/usage-server.inc" "$d/njs/"
    if [ "$1" = 1 ]; then openssl rand -hex 32 > "$d/njs/salt.txt"; fi
    chmod -R a+rX "$d"
    echo "$d"
}

# start <container name> <confd> <nginx.conf>: prints the host port. The caller adds the name to NAMES (this runs in a
# subshell).
start() {
    local name="$1"
    docker run -d --name "$name" -p 127.0.0.1::80 \
        -v "$3:/etc/nginx/nginx.conf:ro" -v "$2:/etc/nginx/conf.d:ro" -v "$SRV:/srv:ro" "$IMAGE" >/dev/null
    local port=""
    for _ in $(seq 1 50); do
        port="$(docker port "$name" 80/tcp 2>/dev/null | head -1 | sed 's/.*://')"
        if [ -n "$port" ] && curl -s -o /dev/null "http://127.0.0.1:$port/web/" 2>/dev/null; then break; fi
        sleep 0.1
    done
    if [ "$(docker inspect -f '{{.State.Running}}' "$name" 2>/dev/null)" != true ]; then
        echo "container $name did not start:" >&2; docker logs "$name" 2>&1 | tail -5 >&2; return 1
    fi
    echo "$port"
}

UA="tauri-plugin-updater/2.14.0"
DAY="2026-12-10"
# get <path> <ip|-> [host] [extra curl args…]: prints the status.
get() {
    local path="$1" ip="$2" host="${3:-lapinbim.com}"
    shift 3 || shift $#
    local args=(-s -o /dev/null -w '%{http_code}' -H "Host: $host" -H "User-Agent: $UA" -H "X-Usage-Test-Day: $DAY")
    [ "$ip" != "-" ] && args+=(-H "CF-Connecting-IP: $ip")
    curl "${args[@]}" "$@" "http://127.0.0.1:$PORT$path"
}
report() { curl -s -H 'Host: lapinbim.com' -H "X-Usage-Test-Day: $DAY" "http://127.0.0.1:$PORT/_usage${1:-}"; }
# field <json> <js expression over r (the report) and t (its first day)>
field() { node -e 'const r=JSON.parse(process.argv[1]); const t=r.days[0]; const v=('"$2"'); console.log(v===undefined?"undefined":String(v))' "$1"; }

docker image inspect "$IMAGE" >/dev/null 2>&1 || docker pull -q "$IMAGE" >/dev/null
NJS="$(docker run --rm "$IMAGE" sh -c 'apk info -v 2>/dev/null | grep -o "njs-[0-9.r-]*"' || true)"
echo "image $IMAGE, $NJS"

# ── 1. Counting, with a salt ────────────────────────────────────────────────────────────────────────────────────
echo "1. counting"
CONFD="$(make_confd 1 main)"
NAME="lapin-usage-test-$$-main"; NAMES+=("$NAME")
PORT="$(start "$NAME" "$CONFD" "$HERE/nginx.conf")"
T="$(docker exec "$NAME" nginx -t 2>&1)" && pass "nginx -t" || fail "nginx -t" "$T"
check "js_shared_dict_zone in this njs" "ok" "$(docker exec "$NAME" sh -c 'grep -q js_shared_dict_zone /etc/nginx/modules/ngx_http_js_module.so && echo ok')"

A=203.0.113.10; B=203.0.113.11; C=2001:db8::12; D=198.51.100.13
# Desktop apps: A on macOS twice (200, then 304), B on Windows, C on Linux (two packages), D on macOS via the old endpoint.
check "update 200" 200 "$(get /updates/lapin/darwin-aarch64-app.json $A)"
LM="$(curl -s -o /dev/null -D - -H 'Host: lapinbim.com' "http://127.0.0.1:$PORT/updates/lapin/darwin-aarch64-app.json" | tr -d '\r' | sed -n 's/^Last-Modified: //Ip')"
check "update 304" 304 "$(get /updates/lapin/darwin-aarch64-app.json $A lapinbim.com -H "If-Modified-Since: $LM")"
get /updates/lapin/windows-x86_64-nsis.json $B >/dev/null
get /updates/lapin/linux-x86_64-deb.json $C >/dev/null
get /updates/lapin/linux-x86_64-appimage.json $C >/dev/null
check "old endpoint 200" 200 "$(get /downloads/lapin-update/darwin-aarch64-app.json $D lapin.ciuntucbimstudio.ro)"
check "missing manifest 404" 404 "$(get /updates/lapin/darwin-x86_64-app.json $B)"
check "HEAD not counted (200)" 200 "$(get /updates/lapin/windows-x86_64-nsis.json 192.0.2.99 lapinbim.com -I)"
check "no CF header: served" 200 "$(get /updates/lapin/windows-x86_64-nsis.json -)"
# The web app: /web/ and /app/ on lapinbim.com, /web/ on the catch-all; an asset is not a page load.
get /web/ $A >/dev/null; get /app/ $A >/dev/null; get /web/ $B lapin.ciuntucbimstudio.ro >/dev/null
check "web asset 200" 200 "$(get /web/app.js $C)"
# The site and the guide.
get / $A >/dev/null; get /ro/ $A >/dev/null; get / $B >/dev/null
check "site asset 200" 200 "$(get /assets/site.css $C)"
check "site 404 page" 404 "$(get /nope $C)"
get /docs/ $A >/dev/null; get /docs/walls $B >/dev/null; get /docs/ro/ $B lapin.ciuntucbimstudio.ro >/dev/null
get /docs/shots/a.png $C >/dev/null
check "catch-all / is not the site" 302 "$(get / $D lapin.ciuntucbimstudio.ro)"
# Downloads: A twice and once resumed, B once, the sums file not counted, a missing file 404.
get /download/lapin/Lapin_0.1.1_aarch64.dmg $A >/dev/null
get /download/lapin/Lapin_0.1.1_aarch64.dmg $A >/dev/null
check "resumed download 206" 206 "$(get /download/lapin/Lapin_0.1.1_aarch64.dmg $A lapinbim.com -H 'Range: bytes=1000-')"
get /download/lapin/Lapin_0.1.1_x64-setup.exe $B >/dev/null
get /download/lapin/SHA256SUMS.txt $B >/dev/null
check "missing download 404" 404 "$(get /download/lapin/nope.dmg $B)"

R="$(report)"
check "report enabled" true "$(field "$R" r.enabled)"
check "report today first" "$DAY" "$(field "$R" t.day)"
check "app.darwin unique (200+304 same visitor, old endpoint)" 2 "$(field "$R" 't.unique["app.darwin"]')"
check "app.windows unique (HEAD, 404, no CF not counted)" 1 "$(field "$R" 't.unique["app.windows"]')"
check "app.linux unique (two packages, one visitor)" 1 "$(field "$R" 't.unique["app.linux"]')"
check "app.total unique" 4 "$(field "$R" 't.unique["app.total"]')"
check "app.darwin requests" 3 "$(field "$R" 't.requests["app.darwin"]')"
check "app.total requests" 6 "$(field "$R" 't.requests["app.total"]')"
check "web unique" 2 "$(field "$R" t.unique.web)"
check "web requests" 3 "$(field "$R" t.requests.web)"
check "site unique" 2 "$(field "$R" t.unique.site)"
check "site requests" 3 "$(field "$R" t.requests.site)"
check "docs unique" 2 "$(field "$R" t.unique.docs)"
check "docs requests" 3 "$(field "$R" t.requests.docs)"
check "download dmg unique" 1 "$(field "$R" 't.unique["download.Lapin_0.1.1_aarch64.dmg"]')"
check "download dmg requests (resume not counted)" 2 "$(field "$R" 't.requests["download.Lapin_0.1.1_aarch64.dmg"]')"
check "download exe unique" 1 "$(field "$R" 't.unique["download.Lapin_0.1.1_x64-setup.exe"]')"
check "download sums not counted" undefined "$(field "$R" 't.unique["download.SHA256SUMS.txt"]')"
check "nothing missed" 0 "$(field "$R" t.missed)"
check "since set" true "$(field "$R" 'typeof r.since === "string"')"
check "14 days by default" 14 "$(field "$R" r.days.length)"
check "unique keys in memory" 16 "$(field "$R" r.usage_keys.entries)"

# Another day: the same visitor counts again, on that day only; yesterday's numbers stay.
DAY="2026-12-11"
get /updates/lapin/darwin-aarch64-app.json $A >/dev/null
get /updates/lapin/darwin-aarch64-app.json $A >/dev/null
R="$(report)"
check "next day: today first" 2026-12-11 "$(field "$R" t.day)"
check "next day: app.darwin unique" 1 "$(field "$R" 't.unique["app.darwin"]')"
check "next day: app.darwin requests" 2 "$(field "$R" 't.requests["app.darwin"]')"
check "next day: yesterday kept" 2 "$(field "$R" 'r.days[1].unique["app.darwin"]')"
check "days=3" 3 "$(field "$(report '?days=3')" r.days.length)"

# report.mjs prints it as a table.
printf '%s' "$R" > "$WORK/report.json"
TABLE="$(node "$HERE/report.mjs" --file "$WORK/report.json" 2>&1)" || true
check "report.mjs table" true "$(grep -qE '^2026-12-11 +1/2 +1/2 ' <<<"$TABLE" && grep -q 'app.darwin' <<<"$TABLE" && echo true || echo false)"
[ -n "${USAGE_SHOW_TABLE:-}" ] && printf '%s\n' "$TABLE"

# The report through Cloudflare: hidden, and not cacheable when shown.
check "/_usage with CF header: 404" 404 "$(get /_usage 192.0.2.1)"
check "/_usage with CF header on the catch-all: 404" 404 "$(get /_usage 192.0.2.1 lapin.ciuntucbimstudio.ro)"
H="$(curl -s -o /dev/null -D - -H 'Host: lapinbim.com' "http://127.0.0.1:$PORT/_usage" | tr -d '\r')"
check "/_usage Cache-Control" 1 "$(grep -ci '^Cache-Control: no-store' <<<"$H")"
check "/_usage X-Robots-Tag" 1 "$(grep -ci '^X-Robots-Tag: noindex' <<<"$H")"

# The sites' own logs go on as before: one line per request, in their formats (main on the catch-all, lapinbim).
LOGS="$(docker logs "$NAME" 2>/dev/null)"
check "catch-all still logs its requests (main)" true "$(grep -q '"GET /docs/ro/ HTTP/1.1" 200 .*"-"$' <<<"$LOGS" && echo true || echo false)"
check "lapinbim.com still logs its requests" true "$(grep -qE '^\[[^]]+\] "GET /ro/ HTTP/1.1" 200 ' <<<"$LOGS" && echo true || echo false)"

# Nothing identifying anywhere: not in the report, not in the logs.
ALL_IPS=("$A" "$B" "$C" "$D" 192.0.2.99 192.0.2.1)
# The image's access.log and error.log are links to the container's stdout and stderr: docker logs holds both.
check "access.log and error.log go to docker logs" "/dev/stdout /dev/stderr" \
    "$(docker exec "$NAME" sh -c 'echo $(readlink /var/log/nginx/access.log) $(readlink /var/log/nginx/error.log)')"
LOGS="$(docker logs "$NAME" 2>&1)"
leak=""
for ip in "${ALL_IPS[@]}"; do
    grep -qF "$ip" <<<"$R" && leak="$leak report:$ip"
    grep -qF "$ip" <<<"$LOGS" && leak="$leak log:$ip"
done
check "no test IP in the report or the logs" "" "$leak"
check "no hash-shaped key in the report" 0 "$(grep -cE '[A-Za-z0-9_-]{22}' <<<"$R" || true)"
check "no njs error in the logs" 0 "$(grep -ciE 'js (exception|error)|js_|SharedMemory' <<<"$LOGS" || true)"
check "the day's key not in the logs" 0 "$(grep -cE '[0-9a-f]{64}' <<<"$LOGS" || true)"

# ── 2. No salt: off, nginx still starts and serves ──────────────────────────────────────────────────────────────
echo "2. no salt"
CONFD="$(make_confd 0 nosalt)"
NAME="lapin-usage-test-$$-nosalt"; NAMES+=("$NAME")
PORT="$(start "$NAME" "$CONFD" "$HERE/nginx.conf")"
T="$(docker exec "$NAME" nginx -t 2>&1)" && pass "nginx -t" || fail "nginx -t" "$T"
check "serves without a salt" 200 "$(get /updates/lapin/darwin-aarch64-app.json $A)"
check "web without a salt" 200 "$(get /web/ $A)"
R="$(report)"
check "report: off" false "$(field "$R" r.enabled)"
check "report: nothing counted" 0 "$(field "$R" 'Object.keys(t.unique).length + Object.keys(t.requests).length')"
check "no njs error in the logs" 0 "$(docker logs "$NAME" 2>&1 | grep -ciE 'js (exception|error)|SharedMemory' || true)"

# ── 3. A full usage_keys: no crash, no eviction, the misses reported ────────────────────────────────────────────
echo "3. full dictionary"
CONFD="$(make_confd 1 full)"
sed 's/zone=usage_keys:64m/zone=usage_keys:64k/' "$HERE/nginx.conf" > "$WORK/nginx-small.conf"
NAME="lapin-usage-test-$$-full"; NAMES+=("$NAME")
PORT="$(start "$NAME" "$CONFD" "$WORK/nginx-small.conf")"
N=1500
seq 1 $N | sed -E 's/^([0-9]+)$/\1/' | xargs -P 16 -I{} sh -c \
    'i={}; curl -s -o /dev/null -w "%{http_code}\n" -H "Host: lapinbim.com" -H "X-Usage-Test-Day: '"$DAY"'" -H "CF-Connecting-IP: 10.$((i / 65536)).$((i / 256 % 256)).$((i % 256))" http://127.0.0.1:'"$PORT"'/web/' \
    > "$WORK/full-status.txt"
check "every request served" "$N" "$(grep -c '^200$' "$WORK/full-status.txt")"
R="$(report)"
check "some visitors missed" true "$(field "$R" 't.missed > 0')"
check "counted + missed = visitors" "$N" "$(field "$R" '(t.unique.web || 0) + t.missed')"
check "requests all counted" "$N" "$(field "$R" t.requests.web)"
check "report says full" true "$(field "$R" r.usage_keys.full)"
# Visitors already counted stay counted (no eviction): count them again, nothing changes.
before="$(field "$R" t.unique.web)"
get /web/ 10.0.0.1 >/dev/null
check "a counted visitor is not counted again" "$before" "$(field "$(report)" t.unique.web)"
echo "  ($(field "$R" t.unique.web) visitors fit in 64k, $(field "$R" r.usage_keys.entries) entries)"
check "still serving" 200 "$(get /web/ 10.200.0.1)"
check "no crash in the logs" 0 "$(docker logs "$NAME" 2>&1 | grep -ciE 'js (exception|error)|signal|exited|SharedMemory' || true)"

# ── 4. The server's real configuration (optional) ───────────────────────────────────────────────────────────────
if [ -n "${USAGE_REAL_CONF:-}" ]; then
    echo "4. the server's configuration (copies in USAGE_REAL_CONF)"
    REAL="$WORK/real"
    mkdir -p "$REAL/njs"
    cp "$USAGE_REAL_CONF"/*.conf "$USAGE_REAL_CONF"/*.inc "$REAL/"
    cp "$HERE/njs/usage.js" "$HERE/njs/usage-server.inc" "$REAL/njs/"
    openssl rand -hex 32 > "$REAL/njs/salt.txt"
    for f in default.conf lapinbim.conf; do
        "$HERE/patch-conf.sh" "$REAL/$f" "$REAL/$f.new" && mv "$REAL/$f.new" "$REAL/$f" && pass "patch-conf.sh $f" \
            || fail "patch-conf.sh $f"
    done
    check "patch-conf.sh refuses a patched file" 1 "$("$HERE/patch-conf.sh" "$REAL/lapinbim.conf" "$WORK/x" 2>/dev/null && echo 0 || echo 1)"
    chmod -R a+rX "$REAL"
    NAME="lapin-usage-test-$$-real"; NAMES+=("$NAME")
    docker run -d --name "$NAME" -p 127.0.0.1::80 -v "$HERE/nginx.conf:/etc/nginx/nginx.conf:ro" -v "$REAL:/etc/nginx/conf.d:ro" \
        "$IMAGE" >/dev/null
    sleep 1
    PORT="$(docker port "$NAME" 80/tcp | head -1 | sed 's/.*://')"
    T="$(docker exec "$NAME" nginx -t 2>&1)" && pass "nginx -t with the server's files" || fail "nginx -t with the server's files" "$T"
    check "real: /_usage on the local port" 200 "$(curl -s -o /dev/null -w '%{http_code}' -H 'Host: lapinbim.com' "http://127.0.0.1:$PORT/_usage")"
    check "real: /_usage through Cloudflare" 404 "$(get /_usage 192.0.2.1)"
    check "real: catch-all still redirects to /web/" 302 "$(get / 192.0.2.1 lapin.ciuntucbimstudio.ro)"
    check "real: lapinbim.com manifests still 404 when missing" 404 "$(get /updates/lapin/none.json 192.0.2.1)"
    check "real: report stays clean" 0 "$(curl -s -H 'Host: lapinbim.com' "http://127.0.0.1:$PORT/_usage" | grep -c '192.0.2' || true)"
fi

echo
if [ "$FAILS" -eq 0 ]; then echo "all passed"; else echo "$FAILS failed"; exit 1; fi
