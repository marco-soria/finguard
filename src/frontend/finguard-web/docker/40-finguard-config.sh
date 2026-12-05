#!/bin/sh
# Runs before nginx starts (the image's /docker-entrypoint.d hook). Writes the SPA's runtime config and the trusted-proxy
# settings from environment variables (ADR-0022). Any invalid value stops the container with a fixed message.
set -eu

fail() {
    echo "finguard-web: $1" >&2
    exit 1
}

# Identifiers only: the values go into JSON and nginx config, so quotes, spaces and backslashes are refused.
check() {
    name=$1
    value=$2
    pattern=$3
    [ -n "$value" ] || fail "$name is required when AUTH_MODE=entra."
    printf '%s' "$value" | grep -Eq "$pattern" || fail "$name has an invalid format."
}

mkdir -p /tmp/finguard
AUTH_MODE=${AUTH_MODE:-entra}
case "$AUTH_MODE" in
    entra)
        ENTRA_CLIENT_ID=${ENTRA_CLIENT_ID:-}
        ENTRA_AUTHORITY=${ENTRA_AUTHORITY:-}
        ENTRA_API_SCOPE=${ENTRA_API_SCOPE:-}
        check ENTRA_CLIENT_ID "$ENTRA_CLIENT_ID" '^[0-9a-fA-F-]{36}$'
        check ENTRA_AUTHORITY "$ENTRA_AUTHORITY" '^https://[A-Za-z0-9.-]+/[A-Za-z0-9.-]+/?$'
        check ENTRA_API_SCOPE "$ENTRA_API_SCOPE" '^api://[A-Za-z0-9.-]+/[A-Za-z0-9._-]+$'
        # apiBaseUrl empty: the Api is on this origin under /api (no CORS).
        printf '{"apiBaseUrl":"","auth":{"mode":"entra","clientId":"%s","authority":"%s","apiScope":"%s"}}\n' \
            "$ENTRA_CLIENT_ID" "$ENTRA_AUTHORITY" "$ENTRA_API_SCOPE" > /tmp/finguard/runtime-config.json
        ;;
    dev)
        # Only useful with an Api in Development (the /dev/token issuer); never in a deployment.
        printf '{"apiBaseUrl":"","auth":{"mode":"dev"}}\n' > /tmp/finguard/runtime-config.json
        ;;
    *)
        fail "AUTH_MODE must be entra or dev."
        ;;
esac

# The shared proxy in front of this container (D-453). Empty trusts nobody: X-Forwarded-* from callers is ignored and
# the client address is the TCP peer. Set it to the proxy's network to keep the real visitor address (R-69).
conf=/etc/nginx/conf.d/00-trusted-proxy.conf
{
    echo "# Written by 40-finguard-config.sh at container start."
    echo 'geo $realip_remote_addr $finguard_trusted_peer {'
    echo '    default 0;'
    for cidr in $(printf '%s' "${TRUSTED_PROXY_CIDR:-}" | tr ',' ' '); do
        printf '%s' "$cidr" | grep -Eq '^[0-9A-Fa-f:.]+/[0-9]{1,3}$' || fail "TRUSTED_PROXY_CIDR must be a comma-separated list of CIDR ranges."
        echo "    $cidr 1;"
    done
    echo '}'
    for cidr in $(printf '%s' "${TRUSTED_PROXY_CIDR:-}" | tr ',' ' '); do
        echo "set_real_ip_from $cidr;"
    done
    echo 'real_ip_header X-Forwarded-For;'
    echo 'real_ip_recursive on;'
    # The caller's scheme only from a trusted proxy, and only http or https; otherwise this connection's scheme.
    echo 'map "$finguard_trusted_peer:$http_x_forwarded_proto" $finguard_forwarded_proto {'
    echo '    "~^1:(?<proto>https?)$" $proto;'
    echo '    default $scheme;'
    echo '}'
} > "$conf"
