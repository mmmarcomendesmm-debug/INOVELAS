# INOV ELAS V3.1.0 — React + ASP.NET Core 8 + MySQL

## Código atual: V3.1.0 para demonstração

A V3.1 oferece 61 acessos demonstrativos, cinquenta negócios independentes gerenciados por mulheres, distribuídos em dez categorias com cinco negócios cada, noventa profissionais, noventa ofertas e noventa itens de portfólio. A contratação permite escolher Pix de demonstração, cartão no atendimento, dinheiro ou pagamento a combinar; o Pix de demonstração gera QR Code e código de teste locais, sem cobrança bancária. Consulte o [manual completo de demonstração](docs/GUIA_DEMONSTRACAO_V3.md), com todos os logins e o roteiro de contratação.

**Verificação e versão publicada:** a validação desta revisão está descrita em [VERIFICACAO_V3_1.md](docs/VERIFICACAO_V3_1.md). O endpoint `/api/health` identifica a versão e o commit efetivamente servidos no endereço de testes. A versão anterior que estava no servidor era a V2.0.1, sem o conjunto demonstrativo; ter os cadastros no repositório não os tornava disponíveis no aplicativo. A revisão V3.1 corrige a base, o checkout e a publicação da demonstração. O [registro V3.0.1](docs/VERIFICACAO_V3_0_1.md) permanece como histórico da validação local anterior.

A demonstração é habilitada por `App__Environment=testes` ou `Demo__Enabled=true`. O seed é versionado e não sobrescreve os registros existentes. As contas de teste usam senha igual ao login: `admin`, `prestadora1` a `prestadora50` e `usuario1` a `usuario10`. Mesmo `admin/admin` só administra os dados fictícios. O administrador original permanece separado. Ao desabilitar a demonstração, seus registros deixam de aparecer e seus logins deixam de funcionar.

O pagamento demonstrativo não movimenta dinheiro: o cliente simula ou anexa um comprovante, que permanece aguardando conferência até a responsável confirmar. O aceite do horário é uma ação separada. Comprovantes ficam fora da pasta pública e exigem autenticação e autorização do pedido para download. Fotos aceitam até 5 MiB, vídeos MP4/WebM até 30 MiB e comprovantes PDF/JPG/PNG/WebP até 5 MiB.

Roteiro de verificação HTTP, para executar depois que o ambiente estiver com a V3: `python3 scripts/check_demo_v3.py --base-url https://inovelas-testes.up.railway.app --all-logins`. A opção `--write-demo` também cria uma contratação fictícia identificada como verificação e testa mensagens, comprovante, confirmação e proteção do horário; ela nunca chama o gateway real. O resultado dessa execução deve ser guardado como evidência, sem confundir a existência do script com a conclusão dos testes.

Fonte anterior: pacote V2 entregue em 30/11/2026 e revisão 2.0.1 publicada no Railway. Consulte [a configuração original do Railway](docs/RAILWAY_V2.md). As instruções de VPS e os números da planilha abaixo são referências históricas da entrega V2.

O código público não inclui a planilha nem o JSON privado de empresas. A base deve ser enviada diretamente ao servidor por administrador, pela importação protegida, e permanece no MySQL.

## Escopo funcional entregue no código

A V3 inclui o conjunto fictício descrito acima. Os números de 2.040 registros empresariais abaixo referem-se à planilha histórica, que não acompanha o repositório público. A publicação de testes estava sem empresas importadas antes do novo seed; isso não significa que a planilha histórica tenha sido importada.

- **Diretório público:** busca por razão social limpa, CNAE e atividade, filtros por categoria, perfil, região, empresa publicada, catálogo, avaliações.
- **Contas:** cadastro e login com senha hash BCrypt, JWT, perfis de cliente, empreendedora e administrador, atualização de senha e registro de ciência dos termos no cadastro.
- **Vínculo empresarial:** pedido de gestão por CNPJ, fila de comprovação e aprovação humana com registro de data e administrador responsável; impedir reivindicação duplicada; novos negócios passam por moderação.
- **Gestão do negócio:** atualização de perfil, consentimento para exposição de contato comercial, upload de logomarca JPG/PNG/WebP, produtos, serviços, preços, estoque, equipe (papéis, vínculo familiar, habilidades e disponibilidade) e painel financeiro.
- **Pedidos:** criação persistente, controle de estoque com transação, fluxo de confirmação, conclusão, cancelamento e estorno de estoque.
- **PIX:** integração separada com API real do Mercado Pago, criação de cobrança, idempotência por pedido, consulta remota e conciliação. A integração fica indisponível sem credenciais oficiais. Negócios fictícios aceitam exclusivamente o fluxo demonstrativo.
- **Agendamentos:** solicitação de horário, confirmação, início, conclusão, recusa.
- **Mensagens:** conversas privadas de cliente com empresa verificada.
- **Comunidade:** posts, comentários, curtidas e avaliações vinculadas à contratação.
- **Administração:** revisão de cadastros, aprovação de vínculos, consulta de CNPJ, exportação CSV e indicadores. Os 123 registros mencionados na entrega V2 pertencem à base histórica, não ao conjunto fictício V3.

## Referência histórica: planilha da V2 (competência 08/2026)

Os totais desta seção descrevem o arquivo tratado na entrega V2. A planilha e o JSON empresarial privado não acompanham o repositório público. Estes números não são a contagem do ambiente de demonstração V3 e não comprovam importação no servidor atual.

| Conjunto | Empresas | Publicação inicial |
|---|---:|---|
| Seleção principal por primeiro nome | 1.917 | Sim, sem contatos privados |
| Revisão residual | 123 | Não, depende de análise |
| **Total validado** | **2.040** | — |

- CNPJ passou na validação dos dígitos verificadores em todos os registros.
- Prefixos numéricos iniciais e sufixos com 11 dígitos que representam documentos foram **eliminados do nome exibido**. O CNPJ é mantido em coluna própria do banco.
- CNAE principal tem 7 dígitos, inclusive zeros à esquerda. Os CNAEs secundários são preservados.
- Categorias derivadas das divisões da CNAE (por exemplo, 47 = Comércio e varejo; 56 = Alimentação e hospedagem).
- **Aviso de precisão:** a fonte se baseia na frequência de nomes percebidos como femininos; isso **não confirma identidade de gênero nem titularidade**. A responsabilidade pelo CNPJ é conferida antes de habilitar a gestão.
- E-mails, telefones e endereço completo ficam restritos ao banco/área administrativa, e contatos comerciais só são divulgados com autorização explícita de uma responsável verificada.

## Estrutura

```text
api/                   API C# .NET 8 (ASP.NET Core / Entity Framework Core / Pomelo)
  Models/Entities.cs    modelo de dados e índices
  Services/             segurança, importação, pagamentos e seed V3
  Data/                 resumo histórico e demo-v3.json com dados fictícios
frontend/               React 19 + TypeScript + Vite + Arial, site adaptado a celulares
  public/demo/          retratos e portfólios ilustrativos locais, com fontes
docs/                   manuais V3 e referências históricas V2
deploy/                 guia de proxy Caddy e instalação em VPS
scripts/                preparar planilha e backup do MySQL
private/                dados pessoais em JSON (NÃO COMITAR OU PUBLICAR)
docker-compose.yml      3 serviços: db, api, web
.env.example            modelo de configuração; nunca use senhas de exemplo
```

## Referência de instalação em VPS Hostinger (entrega V2)

As instruções a seguir registram o cenário da VPS e do pacote privado V2. O endereço de testes deste projeto usa Railway. Para esse ambiente, consulte [RAILWAY_V2.md](docs/RAILWAY_V2.md) e adapte a configuração à V3. Não é necessário importar a planilha histórica para usar as contas demonstrativas.

1. Copie o diretório do ZIP para a VPS (ex.: `/opt/inovelas`). **Não** suba `private/` para um GitHub público.
2. Crie `.env` com `cp .env.example .env` e altere senhas fortes (MySQL root, MySQL app, admin, JWT) e o domínio real.
3. Confira que `private/empresas_importacao.json` está presente. É a base empresarial privada de agosto de 2026.
4. Execute `bash deploy/instalar_na_vps.sh`. O instalador detecta a rede Docker existente `inov_interna` e conecta o portal ao Caddy sem alterar os contêineres já publicados. Caso o Caddy esteja no host, utiliza a porta de loopback.
5. Verifique `docker compose ps` e `docker compose logs api --tail=100`.
6. Configure DNS do domínio e acrescente **somente a entrada deste site** ao Caddy existente, usando `deploy/Caddyfile-trecho.txt`, sem sobrescrever outros aplicativos. O frontend tem porta de loopback **127.0.0.1:18087** e também o alias interno `inovelas-web` quando conectado à rede Docker do Caddy.
7. Rode `bash deploy/verificar_ambiente.sh`, depois verifique `https://DOMINIO/api/health` e entre com `ADMIN_EMAIL` / `ADMIN_PASSWORD` no portal.
8. Na administração, revise os 123 cadastros e valide a documentação das empreendedoras que reivindicarem empresas.
9. Execute backup após a primeira inicialização e programe `scripts/backup_mysql.sh` no cron, guardando uma cópia criptografada fora da VPS.

### Ativar recebimento de PIX real

Obtenha as credenciais de **produção** de uma conta elegível do Mercado Pago, configure `MERCADO_PAGO_ACCESS_TOKEN` e `MERCADO_PAGO_WEBHOOK_URL=https://DOMINIO/api/payments/mercadopago/webhook`, reinicie a API e confira o recebimento da notificação. **Só faça pagamentos reais após verificação contratual/jurídica do modelo de cobrança, titularidade da conta recebedora e repasse às empresas participantes.** O pacote não implementa split automático ou repasse para múltiplos CNPJs: o dinheiro cai na conta configurada. Sem essas credenciais, use os pedidos com pagamento combinado fora da plataforma.

### Operação e privacidade

- Senhas do servidor ficam em `.env`, que não deve ir ao versionamento; nunca envie o arquivo ao chat.
- MySQL não expõe nenhuma porta pública. API só recebe requisições pela rede do Docker. Nginx usa o Caddy para HTTPS.
- Os dados empresariais de origem podem estar desatualizados; revise vínculos, status de MEI e direito de exposição antes de campanhas.
- Backup local comprimido e restrito; estabeleça rotação externa, registro de incidentes e política de privacidade para adequação à LGPD.
- A criação inicial do banco usa `EnsureCreatedAsync`. Mudanças futuras no esquema exigirão migrações EF Core antes de atualizar produção; realize backup prévio.
- Os serviços são **código implementado**, não uma alegação de que estão publicados. Somente serão operacionais após `docker compose up` em infraestrutura apta, configuração dos segredos, domínio e testes de aceitação.

## Desenvolvimento local

Requer .NET SDK 8, Node.js 20+, MySQL 8 e variáveis `ConnectionStrings__Default` e `Jwt__Key` configuradas. `npm install && npm run dev` na pasta `frontend` e `dotnet run --project api` para a API. O proxy Vite aponta para a porta 8080 da API.

## Validação dos arquivos de importação

O script `scripts/preparar_base.py` tem origem em arquivos intermediários JSON exportados da planilha. O JSON privado já está pronto para a importação; não é necessário executar novamente o script para usar o sistema. Preserve a planilha original fora do repositório público. Para importar nova competência com segurança, desenvolva rotina de atualização que não sobrescreva perfis confirmados nem cadastros criados por usuárias.

### Pagamentos combinados

Na V3, o cliente envia um comprovante privado e a empreendedora usa **Confirmar recebimento** no painel de pedidos somente após conferir o recebimento fora do sistema. Nos negócios fictícios, a ação se chama **Confirmar pagamento simulado** e não declara uma transferência real. A confirmação exige um comprovante enviado. A API grava `PaidAt` e `PaymentConfirmedBy`, e o painel utiliza os pedidos com pagamento registrado. Para PIX integrado, a API consulta o provedor de pagamentos e não aceita essa confirmação manual.

### Atenção à rede do Caddy já instalado

Na VPS com Caddy em contêiner (`inov-web-1`, rede `inov_interna`), **não utilize** `127.0.0.1:18087` como alvo dentro do Caddy: o localhost de um contêiner é o próprio contêiner. Use `reverse_proxy inovelas-web:80` depois de adicionar `deploy/docker-compose.caddy.yml`. O script de instalação detecta a rede e já inclui o arquivo auxiliar, sem alterar as rotas dos outros projetos. O Caddyfile deve ser editado manualmente apenas para acrescentar o novo domínio.

### Conformidade e aceitação antes do uso público

O cadastro registra a data da ciência dos termos e a moderação registra quem aprovou a empresa ou o vínculo. A aplicação, por si só, **não constitui parecer de conformidade com a LGPD**: antes de oferecer o serviço ao público, a operadora precisa publicar uma política de privacidade e termos jurídicos oficiais, definir canal de atendimento ao titular, prazo de retenção e rotina de resposta a incidentes. Também deve revisar os dados cuja origem é a seleção de nomes, e cumprir as obrigações de segurança e informação.

## Histórico da entrega V2.0 — interface e fluxos do MVP

Esta seção preserva as decisões e os limites documentados na entrega V2.0. Ela não descreve o estado da V3 nem o resultado de sua publicação.

A V2 foi feita tendo como referência o repositório `mmmarcomendesmm-debug/INOVELAS` (telas `ExploreView`, `ProfileView`, `BookingView`, `CalendarView`, `CheckoutView`, `DashboardView`, `Sidebar` e `ReviewsView`). A tela de apresentação foi mantida e os fluxos foram integrados à API ASP.NET Core/MySQL. Naquele pacote, não havia vendas, notas ou usuários fictícios inseridos para demonstração. A V3 acrescentou explicitamente o conjunto fictício descrito no início deste documento.

- Seletor explícito dos **dois módulos** (Solicitante / Prestadora), navegação própria e home da solicitante.
- Vitrine com cartões de foto, CNAE, avaliação de clientes reais, preço de partida quando há oferta, favoritos com persistência MySQL, perfil com portfólio e notas.
- Modal de contratação por etapas (serviço/produto → data/horário no caso de serviço → pagamento → recibo), pedido e agendamento criados **na mesma transação** em `/api/checkout`.
- Agenda mensal dinâmica para as duas partes; prestadora confirma/recusa/inicia/conclui; cliente pode cancelar **solicitação ainda não confirmada e não paga**. Lista de horários ocupados contém apenas agendamentos confirmados, sem expor clientes.
- As conversas exibem o nome da empresa/cliente e a última mensagem. Painel de prestadora inclui consulta às avaliações reais.
- Na entrega V2.0, a API de saúde retornava `version: "2.0.0"`. O código atual V3.1 retorna `version: "3.1.0"`; a resposta do servidor depende da versão publicada.

**Documentação de aceitação e limitações:** `docs/GUIA_DE_HOMOLOGACAO_ATE_03_DE_DEZEMBRO.md`.

**Antes de atualizar um MySQL existente:** faça backup. O bootstrap cria a tabela `CustomerFavorites` e, quando não existe, adiciona a coluna opcional `Appointments.OrderId`, sem apagar registros anteriores. Outras alterações de modelo futuras exigirão migrações controladas do EF Core.

**Registro histórico da verificação V2:** naquela entrega, o frontend foi analisado sintaticamente como TSX e verificado com checagem estática de tipos sob declarações auxiliares, além da integridade dos arquivos. Não houve compilação Docker/.NET nem execução do fluxo de pagamentos naquele ambiente, que não dispunha de SDK .NET/Docker ou pacotes npm acessíveis. Esse registro não deve ser usado como resultado de validação da V3. A publicação e os testes da V3 precisam de evidências próprias.
