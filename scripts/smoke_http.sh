#!/usr/bin/env bash
# Testes não destrutivos após a publicação. Não cria pedidos nem envia pagamentos.
set -euo pipefail
BASE="${1:-http://127.0.0.1:18087}"
echo "INOV ELAS — testes HTTP em $BASE"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
curl -fsS --max-time 20 "$BASE/api/health" > "$TMP/health.json"
curl -fsS --max-time 20 "$BASE/api/categories" > "$TMP/categories.json"
curl -fsS --max-time 20 "$BASE/api/companies?page=1&limit=1" > "$TMP/companies.json"
curl -fsS --max-time 20 "$BASE/api/config" > "$TMP/config.json"
python3 - "$TMP" <<'PY'
import sys,json,pathlib
p=pathlib.Path(sys.argv[1]); get=lambda f:json.loads((p/(f+'.json')).read_text())
health=get('health'); categories=get('categories'); companies=get('companies'); cfg=get('config')
assert health['status']=='ok' and health.get('version')=='3.0.0',health
assert isinstance(categories,list) and categories,'Categorias vazias'
assert companies['total']>0 and len(companies['data'])==1,'Catálogo vazio'
if cfg.get('demoEnabled'): assert companies['total']>=10,'Demonstração incompleta'
assert isinstance(cfg.get('pixEnabled'),bool),'Configuração PIX inválida'
c=companies['data'][0]
assert c.get('ratingAverage',0)>=0 and c.get('reviewCount',0)>=0,c
assert 'contactPhone' in c and 'contactEmail' in c,'Campos públicos ausentes'
if not c.get('isDemo') and c.get('ownerStatus')=='unclaimed':
 assert c['contactPhone'] is None and c['contactEmail'] is None,'Contatos originais não devem ser divulgados sem autorização'
print('API:',health['service'],health['version'])
print('Empresas no diretório:',companies['total'])
print('Categorias:',len(categories))
print('PIX habilitado:',cfg['pixEnabled'])
print('Perfil e proteção de contatos não reivindicados: OK')
PY
FIRST="$(python3 -c 'import json,sys;print(json.load(open(sys.argv[1]))["data"][0]["id"])' "$TMP/companies.json")"
TODAY="$(TZ=America/Belem date +%F)"
curl -fsS --max-time 20 "$BASE/api/companies/$FIRST" > "$TMP/profile.json"
curl -fsS --max-time 20 "$BASE/api/companies/$FIRST/reviews" > "$TMP/reviews.json"
curl -fsS --max-time 20 "$BASE/api/companies/$FIRST/busy?date=$TODAY" > "$TMP/busy.json"
python3 - "$TMP" <<'PY'
import sys,json,pathlib
p=pathlib.Path(sys.argv[1]); get=lambda f:json.loads((p/(f+'.json')).read_text())
assert get('profile').get('id') and isinstance(get('reviews'),list)
assert isinstance(get('busy').get('busy'),list)
print('Perfil, avaliações e consulta de agenda: OK')
PY
STATUS="$(curl -sS --max-time 20 -o /dev/null -w '%{http_code}' "$BASE/api/favorites")"
[ "$STATUS" = "401" ] || { echo "Favoritos sem login deveriam responder HTTP 401 (retornou $STATUS)" >&2; exit 1; }
echo 'Acesso a favoritos protegido por login: OK'
echo 'Verificações não destrutivas concluídas. Execute o roteiro de homologação manual antes de abrir ao público.'
