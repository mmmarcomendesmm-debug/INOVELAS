#!/bin/sh
set -eu
mkdir -p /data/uploads
chown inovelas:inovelas /data/uploads
exec runuser -u inovelas -- dotnet /app/InovElas.Api.dll
