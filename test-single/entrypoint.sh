#!/bin/sh
set -eu

children=""

stop_children() {
    for child in $children; do
        kill -TERM "$child" 2>/dev/null || true
    done
    wait || true
}
trap stop_children INT TERM

export ASPNETCORE_ENVIRONMENT="${ASPNETCORE_ENVIRONMENT:-Development}"
export ProxyService__BaseUrl=http://127.0.0.1:7401
export UsersService__BaseUrl=http://127.0.0.1:7400
export ASPNETCORE_URLS=http://+:7400

AppSettings__LogFilePath=/var/log/pelican/proxy dotnet /app/proxy/Pelican.Proxy.dll &
children="$children $!"

proxy_ready=0
for attempt in $(seq 1 60); do
    if curl --silent --fail http://127.0.0.1:7401/api/info >/dev/null; then
        proxy_ready=1
        break
    fi
    sleep 2
done

if [ "$proxy_ready" -ne 1 ]; then
    echo "Pelican.Proxy did not become ready before dependent services startup."
    stop_children
    exit 1
fi

dotnet /app/users/Pelican.Users.dll &
children="$children $!"

ASPNETCORE_URLS=http://+:7406 dotnet /app/event/Pelican.EventEditor.dll &
children="$children $!"

ASPNETCORE_URLS=http://+:7407 AppSettings__LogFilePath=/var/log/pelican/consumers dotnet /app/consumers/Pelican.Consumers.dll &
children="$children $!"

ASPNETCORE_URLS=http://+:7408 AppSettings__LogFilePath=/var/log/pelican/conferences dotnet /app/conferences/Pelican.Conferences.dll &
children="$children $!"

nginx -g 'daemon off;' &
children="$children $!"

while :; do
    for child in $children; do
        if ! kill -0 "$child" 2>/dev/null; then
            echo "A required Pelican process exited; stopping the container."
            stop_children
            exit 1
        fi
    done

    if ! curl --silent --fail http://127.0.0.1:7400/api/info >/dev/null \
        || ! curl --silent --fail http://127.0.0.1:7401/api/info >/dev/null \
        || ! curl --silent --fail http://127.0.0.1:7406/api/info >/dev/null \
        || ! curl --silent --fail http://127.0.0.1:7407/api/info >/dev/null \
        || ! curl --silent --fail http://127.0.0.1:7408/api/info >/dev/null \
        || ! curl --silent --fail http://127.0.0.1/ >/dev/null; then
        sleep 2
        continue
    fi
    sleep 5
done
