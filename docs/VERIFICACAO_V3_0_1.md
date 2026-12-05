# INOV ELAS V3.0.1 — registro de verificação

**Data:** 5 de dezembro de 2026. **Ambiente:** instalação local isolada, com banco MySQL real e aplicação completa. **Publicação:** pendente no Railway.

## Execução confirmada

Foram utilizados MySQL Community Server 8.0.46, SDK .NET 8.0.428, API ASP.NET Core e frontend React/TypeScript compilado. Os testes de integração e as capturas do manual usaram a API em funcionamento, sem substituir suas respostas por dados de um mock.

| Verificação | Resultado observado |
|---|---|
| Compilação da API | Release concluído, zero erros e zero avisos |
| Compilação do frontend | TypeScript e Vite concluídos |
| Contas | Os 21 logins pedidos autenticaram com o perfil correspondente |
| Catálogo | 10 negócios, 50 profissionais, 50 ofertas e 50 itens iniciais de portfólio |
| Reinício da API | Mesmas contagens após reiniciar; nenhum registro inicial duplicado |
| Busca | Encanador, pedreiro e manicure localizaram os negócios esperados |
| Contratação | Pedido e agendamento registrados com o preço da oferta |
| Comprovante | Envio e download autorizados; envio não confirma recebimento automaticamente |
| Privacidade | Visitante, outro cliente e outra prestadora não acessam comprovante alheio |
| Recebimento | A responsável confirmou a simulação; nova simulação após confirmação foi recusada |
| Agenda | Horário confirmado bloqueou nova contratação no mesmo instante |
| Concorrência | Duas confirmações para o mesmo horário resultaram em um aceite e um conflito |
| Estados | Conclusão sem recebimento e reativação após recusa bloqueadas |
| Mensagens | Comunicação entre cliente e responsável com acesso restrito |
| Foto | JPG enviado e recuperado com conteúdo íntegro; arquivo inválido recusado |
| Vídeo | MP4 enviado, recuperado e publicado no portfólio da empresa |
| Equipe | Disponibilidade alterada, consultada e restaurada; outra prestadora não altera a equipe |
| Navegador | Percurso cliente → prestadora → cliente → administrador; contratação fictícia de R$ 150; zero erros de execução e zero requisições falhas |

Também foram verificadas regressões específicas de interface: seleção da conversa correta, troca de destinatário sem mostrar mensagens antigas, encerramento da sessão após HTTP 401, retorno ao perfil depois do login e enquadramento das fotografias.

## Como repetir o teste HTTP

```bash
python3 scripts/check_demo_v3.py --base-url http://127.0.0.1:8080 --all-logins --write-demo --report /tmp/inovelas-verificacao.json
```

O modo `--write-demo` cria contratações, mensagens e comprovantes fictícios. Ele exige demonstração habilitada e não chama um gateway financeiro real. Execute sobre uma base de demonstração e confira a versão retornada por `/api/health`.

## Escopo e limites

- O ambiente local foi criado especificamente para a conferência. MySQL e API temporários foram encerrados ao terminar.
- Esta verificação não confirma a atualização do banco existente nem a publicação da V3.0.1 no Railway. O servidor de testes ainda retornava V2.0.1 na última consulta desta entrega.
- PIX real estava desativado. Nenhuma transferência, cobrança bancária ou operação de repasse foi executada.
- A base empresarial original de 2.040 registros não foi importada nesta demonstração.
- A agenda pertence ao negócio e controla o instante confirmado. A distribuição do trabalho entre profissionais é combinada pela conversa; não há agenda individual nem cálculo automático da duração de cada serviço.
- O entrypoint do Railway prepara os diretórios persistentes de mídia pública e comprovantes privados; estes últimos recebem permissão 700. Esse ajuste foi revisado estaticamente e deve ser conferido no deploy com o volume do servidor.

O manual acompanha os 21 acessos, os 50 integrantes, os preços fictícios e capturas da aplicação local. Fotografias são ilustrativas e não estabelecem identidade, parentesco, vínculo profissional ou serviço executado.
