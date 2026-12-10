# Lapin's usage counter

How many different computers use Lapin each day (decision 2580), counted in lapin-web's nginx memory, with nothing
identifying ever written to a file or a log.

## What it counts

Per UTC day, **unique** visitors and plain **request** counts, for:

| name | what |
|---|---|
| `app.darwin`, `app.windows`, `app.linux`, `app.other` | desktop apps checking for updates: `GET /updates/<edition>/<target>.json` answered 200 or 304 (the platform is the target's first word), and the old `/downloads/<edition>-update/<target>.json` if that server is hooked too (stage B) |
| `app.total` | the same, across platforms |
| `web` | the browser app's page: `/web/` or `/app/` (lapinbim.com, and `/web/` on lapin.ciuntucbimstudio.ro) |
| `site` | lapinbim.com's own pages (not the app, the guide, downloads, updates, assets or APIs) |
| `docs` | the user guide's pages (`/docs/…`, not its pictures) |
| `download.<file>` | `GET /download/<edition>/<file>` answered 200 or 206 (`SHA256SUMS.txt` left out); a resumed download (a Range not starting at 0) is not a new request |

Only `GET` counts, and only a request that came through Cloudflare (it has `CF-Connecting-IP`). No user-agent
filtering: a crawler loading a page is a visitor.

## How, and what it keeps

- A visitor is `HMAC-SHA256(salt + the day's key, day + CF-Connecting-IP)`, cut to 128 bits. **The day's key** is 32
  random bytes made in nginx's memory on the day's first counted request; **the salt** is a random file on the server
  (`/opt/lapin/nginx/njs/salt.txt`, never in git), which also switches the counter on: without it nothing is counted
  and nginx serves as before.
- `usage_keys` (64 MB of shared memory) holds one entry per (day, category, visitor hash), each forgotten after 48 h.
  When it is full, new visitors stop being counted for the rest of the day (`missed` in the report); nothing is
  evicted and nothing fails. Measured: 4 047 entries a MB, so ~260 000 entries, ~50 000 visitors a day.
- `usage_counts` (8 MB) holds the totals, plain numbers per day and name, for 400 days. `usage_secret` holds the
  day's key for 48 h.
- **Memory only.** A restart of lapin-web empties everything: the totals start again from zero and a visitor seen
  earlier that day counts again. The report gives `since` (the first counted request after the start) so the numbers
  are read with that in mind. `nginx -s reload` keeps the memory. Persisting is deliberately not done: it would write
  the hashes to disk.
- The counting runs in nginx's log phase, after the response has gone (`js_set $usage_counted`, read by an
  `access_log /dev/null … if=$usage_counted` that is never true): it never delays, changes or fails a response, and
  logs nothing. No IP, hash or key appears in any log (the test checks the container's logs).
- lapinbim.com's access log stays without IP addresses, as its privacy page says. The catch-all server
  (lapin.ciuntucbimstudio.ro) keeps the image's `main` format exactly as before.

## The files

| file | on the server |
|---|---|
| `nginx.conf` | `/opt/lapin/nginx-main.conf` → `/etc/nginx/nginx.conf` (the image's own file + the njs module + the zones) |
| `njs/usage.js` | `/opt/lapin/nginx/njs/usage.js` |
| `njs/usage-server.inc` | `/opt/lapin/nginx/njs/usage-server.inc` (the hook and `location = /_usage`, included in a server block) |
| — | `/opt/lapin/nginx/njs/salt.txt` (made on the server) |
| `patch-conf.sh` | adds the include to copies of `default.conf` and `lapinbim.conf` |
| `docker-compose.diff` | the one mount added to `/opt/lapin/docker-compose.yml` |
| `report.mjs` | run on the Mac: the report as a table |
| `test.sh` | the local test (Docker), touches no server |

`/etc/nginx/conf.d` only includes `*.conf`, so nothing in `njs/` is loaded by itself.

## Test (local)

```sh
deploy/web/usage/test.sh
# also nginx -t and a few requests on copies of the server's files (read with ssh … cat, kept in a temp folder):
USAGE_REAL_CONF=<folder with default.conf, lapinbim.conf, headers.inc, lapinbim-headers.inc> deploy/web/usage/test.sh
```

It starts throwaway `nginx:1.27-alpine` containers and checks: unique and request counts per category, 200 and 304,
the same visitor twice, HEAD and 404 and no-Cloudflare requests not counted, the next day (the fixture lets a test
header choose the day; production configuration has no such hook), `/_usage` hidden through Cloudflare and sent with
`no-store` and `noindex`, the sites' own logs unchanged, no test IP or key in the logs or the report, no salt → off
and serving, a full `usage_keys` → no crash, misses reported, `nginx -t`.

## Apply on the server

Downtime: one recreate of lapin-web, a few seconds (nginx stops gracefully on SIGQUIT; docker waits up to 10 s, so a
download in flight may be cut). Cloudflare answers 502 meanwhile. Pick a quiet moment, not during a release. Every
other step is invisible to visitors: the edited files are staged and tested in a throwaway container first.

On the Mac, from the repo (DEPLOY_SERVER from `deploy/web/.env`, not printed):

```sh
S=$(grep "^DEPLOY_SERVER=" deploy/web/.env | cut -d= -f2-)
ssh "$S" 'mkdir -p /opt/lapin/usage-staging/njs'
scp deploy/web/usage/nginx.conf "$S:/opt/lapin/usage-staging/nginx-main.conf"
scp deploy/web/usage/njs/usage.js deploy/web/usage/njs/usage-server.inc "$S:/opt/lapin/usage-staging/njs/"
scp deploy/web/usage/patch-conf.sh "$S:/opt/lapin/usage-staging/"
ssh "$S"
```

On the server:

```sh
cd /opt/lapin
D=$(date +%Y%m%d)

# 1. Backups
cp -a docker-compose.yml docker-compose.yml.bak-$D-usage
cp -a nginx/default.conf nginx/default.conf.bak-$D-usage
cp -a nginx/lapinbim.conf nginx/lapinbim.conf.bak-$D-usage

# 2. Stage: a copy of nginx/ with the hook and the counter, and the salt (101 = the image's nginx user)
cp -a nginx usage-staging/conf.d
mkdir -p usage-staging/conf.d/njs
cp usage-staging/njs/usage.js usage-staging/njs/usage-server.inc usage-staging/conf.d/njs/
sh usage-staging/patch-conf.sh nginx/default.conf  usage-staging/conf.d/default.conf
sh usage-staging/patch-conf.sh nginx/lapinbim.conf usage-staging/conf.d/lapinbim.conf
openssl rand -hex 32 > usage-staging/conf.d/njs/salt.txt
chown 101:101 usage-staging/conf.d/njs/salt.txt && chmod 0400 usage-staging/conf.d/njs/salt.txt
diff -u nginx/default.conf usage-staging/conf.d/default.conf; diff -u nginx/lapinbim.conf usage-staging/conf.d/lapinbim.conf

# 3. Test the staged configuration in a throwaway container (the live one is not touched)
docker run --rm -v /opt/lapin/usage-staging/nginx-main.conf:/etc/nginx/nginx.conf:ro \
  -v /opt/lapin/usage-staging/conf.d:/etc/nginx/conf.d:ro nginx:1.27-alpine nginx -t
docker run --rm -u nginx -v /opt/lapin/usage-staging/conf.d:/c:ro nginx:1.27-alpine test -r /c/njs/salt.txt && echo "salt readable"

# 4. Switch (in this order, right after each other: the live nginx must not reload the hooked files before it has
#    the njs module): the counter's files, the compose mount, the two confs, then recreate.
mkdir -p nginx/njs
cp -a usage-staging/conf.d/njs/usage.js usage-staging/conf.d/njs/usage-server.inc usage-staging/conf.d/njs/salt.txt nginx/njs/
cp usage-staging/nginx-main.conf nginx-main.conf
#    edit docker-compose.yml as docker-compose.diff shows (one line under lapin-web's volumes), then:
docker compose config -q && echo "compose ok"
cp usage-staging/conf.d/default.conf nginx/default.conf
cp usage-staging/conf.d/lapinbim.conf nginx/lapinbim.conf
docker compose up -d web          # recreates lapin-web: the downtime
docker exec lapin-web nginx -t

# 5. Check
curl -s -H 'Host: lapinbim.com' http://127.0.0.1:3461/_usage | head -20      # enabled: true
curl -s -o /dev/null -w '%{http_code}\n' https://lapinbim.com/_usage           # 404 (through Cloudflare)
curl -s -o /dev/null -w '%{http_code}\n' https://lapinbim.com/                 # 200
curl -s -o /dev/null -w '%{http_code}\n' https://lapinbim.com/updates/lapin/darwin-aarch64-app.json   # 200
docker logs --since 5m lapin-web 2>&1 | grep -ciE 'js (exception|error)|emerg'   # 0
rm -rf usage-staging
```

The salt file stays on the server; the repo ignores `deploy/web/usage/njs/salt.txt`. Changing `usage.js` later:
copy it to `nginx/njs/` and `docker exec lapin-web nginx -t && docker exec lapin-web nginx -s reload` (the memory is
kept). Changing `nginx.conf`: copy it to `nginx-main.conf` and recreate (a single-file mount keeps the old file
after a replace). Turning the counter off without a restart: `rm nginx/njs/salt.txt` (it stops counting at the next
request; what was counted stays until the next restart).

### Roll back

```sh
cd /opt/lapin
D=<the date of the backups>
cp -a nginx/default.conf.bak-$D-usage nginx/default.conf
cp -a nginx/lapinbim.conf.bak-$D-usage nginx/lapinbim.conf
cp -a docker-compose.yml.bak-$D-usage docker-compose.yml
docker compose up -d web && docker exec lapin-web nginx -t
rm -rf nginx/njs nginx-main.conf      # optional; nothing loads them once the hook and the mount are gone
```

Restore the confs and the compose file together before recreating: the hooked confs need the njs module of
`nginx-main.conf`, and the image's own nginx.conf refuses them.

### Stage B (optional): the old update endpoint

Builds installed before the move to lapinbim.com ask `ciuntucbimstudio.ro/downloads/lapin-update/<target>.json`,
which is served by another container (`cbs-site-web`, `/opt/ciuntucbimstudio-site`, port 3463), not by lapin-web. Its
memory is separate: counting there needs the same three pieces in that container (`nginx-main.conf` mounted,
`njs/` with its own salt in its `nginx/` folder, the include after its server's `server_name` line; its catch-all
needs the `access_log … main;` line restated as here), and its report is read with
`curl -s -H 'Host: ciuntucbimstudio.ro' http://127.0.0.1:3463/_usage`. The two reports add up, but a computer seen
by both on the same day would count twice in `app.total` (rare: an updater stops at the first endpoint that answers).
Not applied yet; that server's configuration lives in the site's private repo.

## Read the report

```sh
node deploy/web/usage/report.mjs              # the last 14 days as a table: unique/requests per name
node deploy/web/usage/report.mjs --days 60
node deploy/web/usage/report.mjs --json
```

On the server: `curl -s -H 'Host: lapinbim.com' http://127.0.0.1:3461/_usage?days=30`. The answer is JSON:
`enabled`, `now`, `since`, `days` (today first: `unique`, `requests`, `missed`), and the fill of `usage_keys` and
`usage_counts`. Through Cloudflare (`CF-Connecting-IP` present) `/_usage` answers 404, so the public cannot read it.
