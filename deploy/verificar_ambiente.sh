#!/usr/bin/env bash
# Script simples de verificação pós-instalação. Rode na VPS após docker compose.
set -euo pipefail
cd "$(dirname "$0")/.."
source .env
BASE="http://127.0.0.1:${WEB_PORT:-18087}"
echo '1) Teste de saúde da API:'
curl -fsS "$BASE/api/health"; echo
printf '\n2) Contagem da lista pública:\n'
curl -fsS "$BASE/api/companies?page=1&limit=1" | python3 -c 'import json,sys;v=json.load(sys.stdin);print("Empresas publicadas:",v.get("total"));assert v.get("total",0)>0'
echo '3) Conteúdo HTML:'
curl -fsS "$BASE/" | grep -q '<html' && echo 'Portal HTML acessível.'
echo 'Verificação HTTP inicial concluída. Continue com teste de login e moderação no navegador.'
