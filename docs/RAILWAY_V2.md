# INOV ELAS V2.0.1 — ambiente de testes

## Origem da versão

Esta publicação parte do pacote `INOV_ELAS_V2_CODIGO_GITHUB_SEM_DADOS_PRIVADOS.zip`, entregue em 30/11/2026, às 23h02 de São Paulo. O pacote substitui o protótipo React de 13/10/2026 como fonte do ambiente de testes. O histórico anterior continua preservado no Git.

O ZIP completo contém o mesmo código e acrescenta somente a base privada de importação. Essa base não pertence ao repositório público nem à imagem Docker.

## Adaptações para hospedagem

- Frontend React e API ASP.NET Core são servidos no mesmo endereço HTTPS.
- O Dockerfile da raiz compila os dois projetos; os Dockerfiles originais continuam disponíveis para a instalação na VPS.
- MySQL tem armazenamento persistente separado. Fotos enviadas ficam em volume no caminho `/data/uploads`.
- A versão aparece na interface e em `/api/health`; a resposta de saúde também verifica a conexão com o banco.
- O bootstrap aguarda o MySQL sem fazer detecção remota antes das tentativas.
- A paleta da interface usa rosa, conforme o pedido já registrado para o projeto.

## Configuração

Variáveis da API: `ConnectionStrings__Default`, `Jwt__Key`, `Admin__Email`, `Admin__Password`, `App__Environment=testes` e `Storage__UploadsPath=/data/uploads`.

O endpoint administrativo `POST /api/admin/companies/import` só existe quando `Import__Enabled=true`. Ele exige login de administrador, valida o lote e acrescenta apenas CNPJs ainda não cadastrados. Desabilite a variável depois da importação inicial. A resposta contém somente contagens.

As credenciais de Mercado Pago permanecem em branco no ambiente de teste. A aplicação não recebe PIX sem a configuração do provedor.

## Identificação e limites

Versão de aplicação: **2.0.1**. Base funcional recuperada: **2.0**. As mudanças deste patch tratam da publicação, validação e paleta; não representam a implementação de todos os pedidos posteriores ainda ausentes do código.

Vídeo de catálogo, notificações externas, confirmação de e-mail e regras individuais de duração/capacidade da agenda continuam dependentes de implementação ou configuração. O ambiente serve para revisão e testes do usuário.
