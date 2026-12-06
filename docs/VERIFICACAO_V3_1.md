# INOV ELAS — Verificação V3.1.0

**Data de referência:** 5 de dezembro de 2026 (horário de Brasília).
**Ambiente destinado à revisão:** testes.
**Endereço:** https://inovelas-testes.up.railway.app

## Problema confirmado

Antes desta correção, o endereço de testes retornava `version: 2.0.1`, commit `bb6b752d2ee11ddcfe9207a5845767979d895634`, zero empresas e nenhuma categoria. O repositório já possuía uma V3 com dez negócios e cinquenta integrantes de equipes; isso não correspondia a cinquenta cadastros independentes na vitrine. O checkout de negócios fictícios também ocultava a seleção de formas de pagamento e não gerava um QR Code demonstrativo.

## Resultado implementado

- Cinquenta negócios independentes, com uma responsável e um acesso por negócio.
- Dez categorias com cinco negócios por categoria.
- Noventa profissionais, noventa serviços com preço e noventa itens de portfólio ilustrativo. As dez equipes originais mantêm seus cinco integrantes; os quarenta novos negócios têm uma profissional cada.
- Sessenta e uma contas de teste: `admin`, `prestadora1` a `prestadora50` e `usuario1` a `usuario10`. A senha de cada conta demonstrativa é igual ao login.
- Quatro escolhas de pagamento: Pix de demonstração, cartão no atendimento, dinheiro e combinar com a prestadora.
- QR Code renderizado localmente, com identificação e valor do pedido, código copiável e possibilidade de reabrir nos detalhes da contratação.
- Indicadores de demonstração calculados a partir do banco de dados.

## Compilação e execução

A compilação de produção do frontend passou por TypeScript e Vite. A API foi publicada com .NET 8 sem erros ou avisos de compilação e executada com MySQL 8.0.46 em ambiente local isolado.

A validação de migração iniciou o aplicativo anterior V3.0.1, incluiu um pedido legado e uma edição deliberada de perfil, e então executou a V3.1.0. Foram preservados todos os registros anteriores comparados, incluindo identificadores, hashes de senha, edição de perfil, pedido, itens e agendamento. O novo seed acrescentou os quarenta negócios sem substituir os dez originais. Reiniciar a API não duplicou os registros. A instalação em um banco vazio também produziu as sessenta e uma contas e os cinquenta negócios esperados.

## Verificações HTTP concluídas

O roteiro `scripts/check_demo_v3.py` passou com `--all-logins --write-demo` no ambiente isolado:

1. Cinquenta negócios publicados e dez filtros de categoria com cinco resultados cada.
2. Perfis com responsável, imagem, descrição, ofertas com preço positivo, equipe e portfólio.
3. Autenticação dos sessenta e um acessos e permissões por perfil, incluindo a gestão exclusiva do negócio da `prestadora50`.
4. Persistência das quatro escolhas de pagamento e compatibilidade de pedidos/clientes anteriores sem subtipo.
5. Código demonstrativo estável, contendo o pedido e o valor corretos; acesso negado a outras contas.
6. Negócios fictícios impedidos de iniciar cobrança pelo endpoint de Pix real.
7. Envio do comprovante mantém o pagamento aguardando conferência; a confirmação cabe à prestadora autorizada.
8. Download privado do comprovante, mensagens entre as partes e bloqueio de acessos indevidos.
9. Confirmação de agenda, disputa simultânea pelo mesmo horário e conclusão do atendimento/pedido.

## Verificações no navegador

O navegador Chromium percorreu o aplicativo real, com respostas da API e do MySQL locais, sem simulação das respostas HTTP. Foram conferidos os cinquenta cartões distintos nas três páginas (18 + 18 + 14), os dez filtros de categoria com cinco resultados, a entrada de `usuario1`, a seleção do serviço e do horário e as quatro opções de pagamento.

Uma contratação com Pix demonstrativo foi criada pela interface. O QR Code SVG renderizado foi convertido em imagem e decodificado por um leitor independente (`jsQR`); o texto lido correspondeu exatamente ao payload retornado pela API. O mesmo código foi reaberto no pedido. Não foram encontrados erros JavaScript ou requisições HTTP com falha durante esse fluxo. As telas também foram conferidas com largura de 390 pixels.

## Conferência da publicação

A conclusão de um build local não confirma publicação. Depois do deploy, `/api/health` deve retornar `status: ok`, `version: 3.1.0` e `database: connected`; o campo `commit` deve corresponder à revisão publicada. `/api/config` deve informar demonstração habilitada e os totais iniciais de 50 prestadoras, 90 profissionais, 10 clientes e 10 categorias. Mudanças realizadas pelos usuários durante os testes podem alterar os totais posteriormente.

Roteiro reproduzível:

```bash
python3 scripts/check_demo_v3.py --base-url https://inovelas-testes.up.railway.app --all-logins
```

A opção `--write-demo` acrescenta contratações fictícias e executa o fluxo de conferência. O script nunca faz pagamento bancário real.

## Limites da demonstração

Os negócios, pessoas, serviços, valores e portfólios são fictícios; as fotografias são ilustrativas e podem se repetir. O payload começa com `INOVELAS-DEMO` e não é um BR Code bancário. Ler ou copiar o QR Code não movimenta dinheiro. Recebimento real exige a integração financeira e a conta recebedora devidamente configuradas; os cadastros fictícios continuam separados desse fluxo.
