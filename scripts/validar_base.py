#!/usr/bin/env python3
import json,re,collections,sys
from pathlib import Path
root=Path(__file__).resolve().parents[1]
p=root/'private/empresas_importacao.json'
r=json.loads(p.read_text(encoding='utf-8'))
assert len(r)==2040
assert len(set(x['cnpj'] for x in r))==2040
assert all(re.fullmatch(r'\d{14}',x['cnpj']) for x in r)
assert all(re.fullmatch(r'\d{7}',x['cnae']) for x in r)
assert all(x['nome'].strip() and not re.match(r'^\d',x['nome']) for x in r)
assert all(not re.search(r'\b\d{11}\b',x['nome']) for x in r)
assert sum(x['status_revisao']=='Revisão manual necessária' for x in r)==123
assert sum(x['status_revisao']!='Revisão manual necessária' for x in r)==1917
print('OK: 2040 CNPJs únicos, 1917 selecionados e 123 em revisão, nomes sem documentos, CNAEs completos')
print('CATEGORIAS:',collections.Counter(x['categoria'] for x in r).most_common(8))
