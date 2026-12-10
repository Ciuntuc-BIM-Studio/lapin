#!/bin/sh
# Adds the usage counter's hook to a copy of lapin-web's default.conf or lapinbim.conf (decision 2580, README.md).
#   patch-conf.sh <in> <out>
# default.conf: after the catch-all's `server_name _;`, its access log restated (the hook's own access_log would drop
# the inherited one) and the include. lapinbim.conf: after `server_name lapinbim.com …;`, the include.
# Writes <out> only; refuses a file that already has the hook. POSIX sh and awk (runs on the server or the Mac).
set -eu
in="$1"; out="$2"
if grep -q 'njs/usage-server.inc' "$in"; then echo "$in already has the hook" >&2; exit 1; fi
awk '
    !done && /^[[:space:]]*server_name _;/ {
        print
        print "    # The usage counter (lapin-pro deploy/web/usage, decision 2580): the include adds a server-level access_log,"
        print "    # which would drop the one inherited from nginx.conf, so that one is restated here."
        print "    access_log /var/log/nginx/access.log main;"
        print "    include /etc/nginx/conf.d/njs/usage-server.inc;"
        done = 1; next
    }
    !done && /^[[:space:]]*server_name lapinbim\.com/ {
        print
        print "    # The usage counter (lapin-pro deploy/web/usage, decision 2580)."
        print "    include /etc/nginx/conf.d/njs/usage-server.inc;"
        done = 1; next
    }
    { print }
    END { if (!done) exit 2 }
' "$in" > "$out" || { echo "no catch-all or lapinbim.com server_name in $in" >&2; rm -f "$out"; exit 1; }
