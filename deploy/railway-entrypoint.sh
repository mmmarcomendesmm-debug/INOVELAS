#!/bin/sh
set -eu
mkdir -p /data/uploads /data/private-payments
chown inovelas:inovelas /data/uploads /data/private-payments
chmod 700 /data/private-payments
exec runuser -u inovelas -- dotnet /app/InovElas.Api.dll
