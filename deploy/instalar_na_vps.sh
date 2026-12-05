#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
if ! docker compose version >/dev/null 2>&1; then echo 'ERRO: instale Docker e Docker Compose na VPS.' >&2; exit 1; fi
if [ ! -f .env ]; then echo 'ERRO: copie .env.example para .env e configure suas senhas e domínio.' >&2; exit 1; fi
if grep -Eq 'COLOQUE_|seudominio' .env; then echo 'ERRO: há valores de exemplo no .env. Configure credenciais e endereço reais.' >&2; exit 1; fi
if [ ! -s private/empresas_importacao.json ]; then echo 'ERRO: arquivo privado de importação não encontrado.' >&2; exit 1; fi
chmod 600 .env private/empresas_importacao.json
set -a; source .env; set +a
if [[ "${#JWT_KEY}" -lt 48 || "${#ADMIN_PASSWORD}" -lt 12 ]]; then echo 'ERRO: configure chave JWT >= 48 caracteres e senha admin >= 12.' >&2; exit 1; fi
COMPOSE=(-f docker-compose.yml)
if docker network inspect "${CADDY_NETWORK:-inov_interna}" >/dev/null 2>&1; then
 echo "Rede existente do Caddy encontrada: ${CADDY_NETWORK:-inov_interna}. Conectando o web INOV ELAS."
 COMPOSE+=(-f deploy/docker-compose.caddy.yml)
else
 echo 'Rede Caddy Docker não encontrada: publicando em 127.0.0.1:18087 para proxy Caddy no host.'
fi
echo 'Construindo ASP.NET Core 8, React e MySQL 8.4...'
docker compose "${COMPOSE[@]}" up -d --build
docker compose "${COMPOSE[@]}" ps
printf '\nVerificar saúde e importação: docker compose logs --tail=100 api\n'
printf 'Depois, configure o domínio sem sobrescrever os sites existentes: deploy/Caddyfile-trecho.txt\n'
