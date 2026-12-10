# The usage counter's hook (decision 2580, deploy/web/usage/README.md), included in a server block of lapinbim.conf and
# default.conf: `include /etc/nginx/conf.d/njs/usage-server.inc;`. Needs the njs module, js_set $usage_counted and the
# zones of deploy/web/usage/nginx.conf.
#
# Counting happens in the log phase, after the response has gone: evaluating `if=` runs usage.count, which counts in
# memory and answers "", so this log line is never written (and /dev/null would take it anyway). It never delays or
# changes a response.
#
# Careful: an access_log in a server block replaces the one the server inherited from http {}. A server that had no
# access_log of its own (default.conf's catch-all) must restate it before this include:
#     access_log /var/log/nginx/access.log main;
# A location with its own access_log (e.g. `access_log off`) is not counted, which is what the counter wants.
access_log /dev/null main if=$usage_counted;

# The report: JSON, only for a request that did not come through Cloudflare (on the server:
# curl -H 'Host: lapinbim.com' http://127.0.0.1:3461/_usage). Through Cloudflare it answers 404.
location = /_usage {
    js_content usage.report;
}
