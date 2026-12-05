# INOV ELAS — Registro de entrega técnica

## Base e integridade

- Entrada: seleção de MEIs ativos de Barcarena fornecida pela contratante, competência 08/2026.
- Registros: 2.040 CNPJs únicos, dos quais 1.917 classificados para seleção principal e 123 pendentes de revisão manual.
- Nomes empresariais limpos (prefixos numéricos e identificadores residuais removidos da exibição); o CNPJ é uma coluna separada e privada.
- CNAE principal com sete dígitos, CNAEs secundários preservados e categoria derivada da divisão da CNAE.
- Contatos pessoais da fonte não são publicados por padrão; devem existir vínculo verificado e consentimento comercial expresso.
- Gênero das responsáveis não é comprovado por inferência sobre o nome da empresa: a confirmação requer curadoria.

## Fluxos implementados em código

- Cadastro e autenticação JWT; perfis cliente / empreendedora / administrador.
- Catálogo por CNAE, atividade econômica e categoria; perfil da empresa e avaliações.
- Solicitação de vínculo empresarial por CNPJ; aprovação administrativa com trilha de data e usuário.
- Cadastro de novas empresas com revisão antes de publicação.
- Cadastro e manutenção de produtos, serviços, estoque, fotos e apresentações comerciais.
- Pedidos persistidos; controle de status e reposição de estoque em cancelamento.
- Pagamento combinado confirmado pela empreendedora com registro de responsável; PIX com integração ao gateway, sem confirmação fictícia.
- Agenda de atendimentos, chat entre clientes e empresas vinculadas, comunidade, comentários, curtidas.
- Gestão de equipe e disponibilidade; dashboard com receitas de pedidos efetivamente marcados como pagos.
- Exportação administrativa CSV, cadastro de contatos comerciais sujeito a consentimento.
- Scripts de implantação Docker, backup e guia de proxy Caddy.

## Verificações realizadas na geração do pacote

- **Aprovado:** validação de integridade dos 2.040 CNPJs e unicidade.
- **Aprovado:** verificação da limpeza dos nomes e preenchimento da classificação por CNAE.
- **Aprovado:** parse sintático TypeScript/TSX nos arquivos principais com TypeScript instalado globalmente.
- **Aprovado:** `python -m py_compile` dos scripts Python.
- **Aprovado:** `bash -n` dos scripts Shell.
- **Pendente no ambiente de publicação:** `dotnet restore`, `dotnet build`, `npm install`, `npm run build`, `docker compose up` e testes ponta a ponta em navegador/BD real. Este ambiente não tinha SDK .NET, Docker nem conectividade DNS para baixar pacotes npm.

## Critérios de aceite no ambiente definitivo

1. `docker compose ps` sem contêiner parado; MySQL saudável.
2. `bash deploy/verificar_ambiente.sh` com `/api/health` OK e 1.917 empresas públicas.
3. Login de administrador real; 123 empresas no filtro Revisão; empresas selecionadas com CNAE correto.
4. Criar conta, aceitar os termos e reivindicar um CNPJ; aprovar por administrador; editar o perfil; publicar produto e serviço.
5. Registrar pedido, testar estoque e registrar recebimento fora da plataforma pela conta autorizada.
6. Criar e confirmar agendamento, enviar mensagem e avaliar após contratação elegível.
7. Verificar permissão: conta comum não lê o cadastro administrativo nem contatos privados da base.
8. Testar responsividade em celular Android e iPhone; fazer backup e testar restauração.
9. Somente ativar PIX após credenciais e verificação efetiva de recebimento do webhook oficial e conta recebedora.
10. Aprovar política de privacidade e termos oficiais, obter domínio/HTTPS e validar processos LGPD antes de expor o serviço ao público.

## Publicação

O ZIP reúne o código e os dados para instalação. **Não significa que o aplicativo já esteja publicado na VPS.** A instalação definitiva exige a VPS, as credenciais de banco, administrador, DNS e, se usado, serviço de pagamento. Não inclua `private/` em repositório público.
