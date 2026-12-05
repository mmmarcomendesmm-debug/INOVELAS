# INOV ELAS 2.0 — versão para integração à VPS Hostinger

**Referência:** repositório GitHub `mmmarcomendesmm-debug/INOVELAS` (MVP de 13/10/2026). Esta entrega reorganiza a interface, preserva a capa do sistema anterior e integra as principais funções do MVP com armazenamento MySQL. **Não é uma prova de que já foi publicada ou testada em servidor real.**

## O que mudou

- Seletor de módulo **Solicitante** / **Prestadora** visível no menu, com navegação e painéis próprios.
- Home da solicitante com atalhos para agenda, pedidos e favoritos.
- Busca por CNAE/categoria, cartões de profissionais com foto verdadeira quando fornecida, preços publicados e avaliações verificadas (sem estrelinhas ou imagens fictícias).
- Perfil comercial com capa, apresentação, catálogo, avaliações e contato após vínculo validado.
- Contratação por etapas; ao escolher serviço, cliente informa data, horário, local/observações e meio de pagamento. Criação transacional de pedido+agendamento.
- Calendário mensal das duas partes, filtros, solicitação, confirmação, recusa, início, conclusão e cancelamentos controlados.
- Favoritos armazenados no MySQL; área de mensagens identifica os participantes, avaliações reais nas vitrines e painel da prestadora.
- Upload de fotos de ofertas e logomarcas; sem estoque ou venda inventados.
- Proteções contra marcação fictícia de PIX e contra cancelamento automático após emissão/registro de cobrança.

## Dados

Importados exclusivamente da planilha fornecida: **2.040 registros únicos** (1.917 na seleção inicial e 123 para revisão). CNAE principal e secundários preservados; CNPJ em campo separado; nomes sem números de documentos. Contatos originais não são públicos sem anuência e titularidade conferida.

## O que configurar e testar na VPS

**Indispensável:** domínio HTTPS, `.env` com senhas, build Docker, confirmação de dados no MySQL, fluxo real de duas contas e aprovação de vínculo. Para PIX, conta de produção Mercado Pago, regra de recebimento/repasse/reembolso; sem isso, somente pagamento combinado. É necessária validação jurídica/LGPD e testes de ponta a ponta. Veja `docs/GUIA_DE_HOMOLOGACAO_ATE_03_DE_DEZEMBRO.md`.

**Não implementado:** verificação de e-mail por SMTP, reembolso PIX automatizado, split de pagamentos entre os CNPJs, escala individual de profissionais com duração e regras configuráveis, notificações externas por WhatsApp/e-mail. Esses pontos exigem decisões de negócio e credenciais adicionais. **Não declare o portal operacional sem homologação.**

## Arquivos entregues

1. ZIP completo, incluindo `private/empresas_importacao.json`: **somente para a VPS**, nunca para GitHub público.
2. ZIP de código sem dados pessoais: para versionamento e análise de código.

GitHub original **não foi atualizado automaticamente por esta entrega**. O código novo está nos dois ZIPs.
