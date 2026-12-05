# INOV ELAS — roteiro de homologação antes da abertura pública

**Meta operacional informada:** quinta-feira, 3 de dezembro de 2026. **Estado desta entrega:** implementação de código empacotada; não foi publicada na VPS nem validada por compilação .NET/NPM neste ambiente. O roteiro abaixo precisa ser executado no servidor real antes de liberar o domínio.

## Dois módulos, mesmas informações persistidas

**Solicitante:** cadastro/login; página inicial pessoal; busca de negócios por nome, CNAE, categoria e atividade; cartões com foto *somente quando cadastrada*, classificação por estrelas de avaliações verdadeiras, favoritos persistidos; perfil da empresa; catálogo de produtos e serviços; contratação; calendário de solicitação de horário; definição do local/observações; pagamento PIX via provedor habilitado ou combinado; acompanhamento de pedidos e status; agenda; mensagens; avaliação após atendimento ou entrega; comunidade.

**Prestadora:** vínculo com CNPJ solicitado e aprovado por administrador; painel gerencial com indicadores derivados do banco; perfil público/foto/contatos opcionais; catálogo com imagens, estoque e preços; pedidos e registro de pagamentos combinados; calendário de solicitações, confirmação, início, conclusão ou recusa; equipe; avaliações recebidas; mensagens; comunidade. **O cadastro de empresa nova não é publicado sem curadoria.**

**Administração:** importação de 2.040 registros; revisão de 123 casos duvidosos; aprovação de responsáveis; exportação CSV; resguardo de contatos cadastrais importados; auditoria de status cadastral.

## Preparar servidor e preservar o que já funciona

1. Crie um backup dos volumes e do banco atual antes de substituir qualquer contêiner. Não derrube o Caddy ou outras aplicações da VPS.
2. Envie o **ZIP completo de produção**; guarde `private/empresas_importacao.json` somente na VPS, com permissão 600. Não faça commit da pasta `private/` no GitHub público.
3. Configure `.env` com senhas fortes, `JWT_KEY` aleatória, e-mail de administração e endereço HTTPS real do portal. Nunca compartilhe senhas em mensagens.
4. Em `/opt/inovelas` ou pasta desejada, execute `bash deploy/instalar_na_vps.sh`. O script liga `web`, `api`, `db`; não altera outras entradas do Caddy. A rede padrão do Caddy é `inov_interna`, configurável.
5. Na configuração existente do Caddy, acrescente apenas a rota do novo domínio. Com Caddy em Docker e mesma rede, use `reverse_proxy inovelas-web:80`. Se Caddy roda no host, use a porta publicada em `127.0.0.1:18087`.
6. Confira `https://SEU_DOMINIO/api/health` com `status=ok` e `version=2.0.0`; confira `docker compose logs api --tail=150` e importe a base. `bash deploy/verificar_ambiente.sh` e `bash scripts/smoke_http.sh https://SEU_DOMINIO` ajudam na conferência.

## Sequência de homologação obrigatória

| Ordem | Responsável | Teste de ponta a ponta | Resultado esperado |
|---|---|---|---|
| 1 | Admin | Entrar com credenciais criadas no `.env`; revisar fila | Painel com 2.040 registros, 1.917 selecionados e 123 para revisão; valores conferidos no banco |
| 2 | Prestadora | Registrar conta, solicitar vínculo com CNPJ verdadeiro | Solicitação pendente; gestão bloqueada antes da aprovação |
| 3 | Admin | Conferir documento e aprovar vínculo | Empresa disponível para a responsável; alteração registrada |
| 4 | Prestadora | Enviar foto, definir descrição, cadastrar 2 serviços e 1 produto com preço/estoque | Fotos e ofertas aparecem no catálogo público; banco persiste após recarga |
| 5 | Solicitante | Criar conta diferente, pesquisar CNAE, adicionar favorito | Busca e cartões com imagem real; favorito reaparece ao entrar novamente |
| 6 | Solicitante | Selecionar serviço, dia, horário, observações e pagamento combinado; confirmar | Pedido e agendamento persistem juntos; ambos iniciam pendentes |
| 7 | Prestadora | Abrir agenda e confirmar; iniciar e concluir | Agenda da solicitante acompanha as mudanças; dois atendimentos não confirmam no mesmo horário exato |
| 8 | Prestadora | Registrar recebimento de pagamento combinado após comprovar valor | Pedido identifica data de pagamento; painel contabiliza receita efetivamente recebida |
| 9 | Solicitante | Avaliar atendimento concluído e enviar mensagem | Nota real atualiza estrelas do perfil; chat só mostra participantes autorizados |
| 10 | Ambos | Testar desktop, Android e iPhone, navegação por módulo | Telas sem perda de funções; acesso HTTPS e upload de imagens funcionando |
| 11 | Admin | Cancelar pedido/solicitação antes de pagar; testar cobrança PIX após ativar conta real | Pedidos não ficam pagos ficticiamente; cancelamento com PIX emitido exige conciliação |
| 12 | TI | Reiniciar contêineres, fazer backup e validar restauração de banco em ambiente separado | Dados persistem; backup recuperável; Caddy existente preservado |

## Pendências externas que impedem declarar “em produção” agora

- Confirmar domínio/DNS/HTTPS e acesso à VPS Hostinger.
- Executar `docker compose up -d --build` no servidor e conferir **compilação real**, logs, conexão, importação e interfaces em navegador/dispositivo.
- Validar juridicamente **termos de uso, política de privacidade, tratamento de dados pessoais e permissões de imagem** antes do uso público.
- Validar manualmente responsáveis das empresas; **nome percebido como feminino não prova gênero/gestão**.
- Fornecer credenciais de produção do gateway **Mercado Pago**, configurar URL da notificação e confirmar destinatário das receitas, regras de estorno e repasses. **Não há split automático entre CNPJs**. Até isso ocorrer, só se pode usar “pagamento combinado”, com registro manual do recebimento.
- E-mail de verificação/recuperação de senha e funcionalidades automáticas de repasse, cancelamento/reembolso de PIX, controle configurável de escala e disponibilidade por profissional **não estão implementados**; dependem de integrações e decisões operacionais adicionais.

**Nota de segurança:** As fotos da planilha não existem — apenas dados cadastrais. O sistema **não fabrica retratos nem avaliações**. A responsável aprovada poderá enviar imagem comercial/foto autorizada para substituir o espaço reservado.
