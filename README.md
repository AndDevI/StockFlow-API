# StockFlow API

API REST de produtos, clientes, pedidos e estoque, feita em C# com ASP.NET Core 10, Entity Framework Core 10 e SQL Server. Confirmar um pedido baixa o estoque de todos os itens ou de nenhum. Cancelar devolve o que foi baixado, uma única vez, mesmo com requisições simultâneas.

O projeto demonstra regras de negócio no domínio, transações, concorrência otimista, contrato HTTP estrito e testes contra um SQL Server real.

É um projeto de portfólio **para uso local**: não tem autenticação. Veja as [limitações](#limitações).

| Documento | Conteúdo |
|---|---|
| [Decisões técnicas](docs/decisoes.md) | O que foi escolhido, por quê e o que se perdeu |
| [Testes](docs/testes.md) | Estratégia, cobertura, roteiro manual e problemas corrigidos |
| [Diagnóstico](docs/diagnostico.md) | Do erro na resposta até a causa no log |

## Arquitetura

Uma única API e um banco, em quatro projetos. As setas indicam quem depende de quem.

```mermaid
flowchart LR
    http([Cliente HTTP]) --> api[Api]
    api --> application[Application]
    api --> infrastructure[Infrastructure]
    infrastructure --> application
    infrastructure --> domain[Domain]
    application --> domain
    infrastructure --> sql[(SQL Server)]
    infrastructure --> viacep([ViaCEP])
```

| Projeto | Responsabilidade |
|---|---|
| `StockFlow.Domain` | Entidades e regras: total do pedido, saldo, transições de estado. Não usa nenhum pacote |
| `StockFlow.Application` | Casos de uso e as interfaces de persistência e de consulta de CEP |
| `StockFlow.Infrastructure` | EF Core, migrations, tradução de erros do banco e cliente do ViaCEP |
| `StockFlow.Api` | Rotas, validação de formato, erros em HTTP e OpenAPI |

### Ciclo do pedido

```mermaid
stateDiagram-v2
    [*] --> Pending: criar, sem reservar estoque
    Pending --> Confirmed: confirmar, com baixa de todos os itens
    Pending --> Canceled: cancelar, sem mexer no estoque
    Confirmed --> Canceled: cancelar, com estorno de todos os itens
```

Qualquer outra transição responde 409. Estado, saldos e movimentos são gravados na mesma transação.

## Como rodar

### Pré-requisitos

| Ferramenta | Versão |
|---|---|
| SDK do .NET | 10.0.405 ou uma 10.0 mais nova |
| Docker com Compose v2 | Verificado com Docker 29 e Compose 5.8 |
| Git, `curl` e `openssl` | Qualquer versão recente |

A imagem do SQL Server é `linux/amd64`, e o contêiner pode usar até 3 GB de memória. Ao subir o contêiner, você aceita a licença do SQL Server Developer, que não permite uso em produção. As portas 1433 e 5080 precisam estar livres.

### Passo a passo

Os comandos são para `bash` no Linux, nesta ordem.

**1. Obtenha o código.**

```bash
git clone https://github.com/AndDevI/StockFlow-API.git
cd StockFlow-API
```

**2. Crie o `.env` com uma senha aleatória para o banco.** O arquivo é ignorado pelo Git.

```bash
cp .env.example .env
chmod 600 .env
sed -i "s/^MSSQL_SA_PASSWORD=$/MSSQL_SA_PASSWORD=Aa1$(openssl rand -hex 24)/" .env
```

**3. Suba o SQL Server e espere ficar saudável.**

```bash
docker compose up -d --wait
```

**4. Carregue o `.env` no terminal.** O Compose lê o arquivo sozinho, mas a API, o `dotnet ef` e os testes não. Repita em cada terminal novo.

```bash
set -a; . ./.env; set +a
```

**5. Compile, crie o banco pelas migrations e inicie a API.**

```bash
dotnet tool restore
dotnet build
dotnet ef database update --project src/StockFlow.Infrastructure --startup-project src/StockFlow.Api
dotnet run --project src/StockFlow.Api
```

**6. Confira em outro terminal.** A resposta esperada é `Healthy`.

```bash
curl http://127.0.0.1:5080/health/ready
```

| Endereço | O que é |
|---|---|
| `http://127.0.0.1:5080/api/v1` | Prefixo da API |
| `http://127.0.0.1:5080/swagger` | Swagger UI, só em Development |
| `http://127.0.0.1:5080/openapi/v1.json` | Contrato OpenAPI, só em Development |
| `http://127.0.0.1:5080/health` | A API está no ar. Não consulta o banco |
| `http://127.0.0.1:5080/health/ready` | A API consegue consultar o banco |

Para parar, use `Ctrl+C` na API e `docker compose down` no banco. Os dados ficam no volume. `docker compose down -v` apaga tudo.

### Alternativa ao `.env` na API: User Secrets

Com o `.env` carregado uma vez, este comando guarda a connection string fora do repositório, em texto puro na sua pasta de usuário. Depois disso, `dotnet run` e `dotnet ef` funcionam em qualquer terminal. Os testes de integração continuam exigindo a variável de ambiente.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "$ConnectionStrings__DefaultConnection" --project src/StockFlow.Api
```

### Se algo falhar

| Mensagem | Causa | Saída |
|---|---|---|
| `defina MSSQL_SA_PASSWORD no arquivo .env` | `.env` ausente ou sem senha | Refaça o passo 2 |
| `Defina a connection string em ConnectionStrings__DefaultConnection` ou `A propriedade ConnectionString não foi inicializada` | `.env` não carregado neste terminal | Refaça o passo 4 |
| `Cannot open database "StockFlow"`, mesmo que seguido de `Login failed` | O banco ainda não foi criado | Rode o `dotnet ef database update` do passo 5 |
| `Login failed for user 'sa'`, sem a mensagem anterior | A senha do `.env` mudou depois de criado o volume | Volte à senha anterior ou, se puder perder os dados, rode `docker compose down -v` e recomece do passo 3 |
| `Failed to bind to address http://127.0.0.1:5080` | Porta em uso | Encerre o outro processo |

Outros casos estão no [roteiro de diagnóstico](docs/diagnostico.md).

## Testes

Os unitários não precisam de banco.

```bash
dotnet test tests/StockFlow.UnitTests
```

Os de integração usam o SQL Server do Compose e a variável `ConnectionStrings__TestConnection`, que já está no `.env`. **Eles apagam e recriam o banco `StockFlow_Tests` a cada execução** e recusam qualquer nome que não termine em `_Tests`. Não acessam a internet.

```bash
dotnet test tests/StockFlow.IntegrationTests
```

O workflow em [`.github/workflows/ci.yml`](.github/workflows/ci.yml) compila em Release, aplica as migrations e roda as duas suítes. Ele ainda não foi executado no GitHub.

## Endpoints

Caminhos relativos a `/api/v1`.

| Método | Caminho | O que faz | Sucesso |
|---|---|---|---|
| POST | `/products` | Cadastra um produto, com saldo zero | 201 |
| GET | `/products` | Lista. Filtros: `name`, `sku`, `isActive` | 200 |
| GET | `/products/{id}` | Consulta | 200 |
| PUT | `/products/{id}` | Substitui os dados, sem alterar o saldo | 200 |
| PATCH | `/products/{id}/status` | Ativa ou inativa | 200 |
| POST | `/customers` | Cadastra um cliente, com endereço opcional | 201 |
| GET | `/customers` | Lista. Filtros: `name`, `isActive` | 200 |
| GET | `/customers/{id}` | Consulta | 200 |
| PUT | `/customers/{id}` | Substitui os dados. Endereço omitido é apagado | 200 |
| PATCH | `/customers/{id}/status` | Ativa ou inativa | 200 |
| GET | `/customers/{id}/orders` | Lista os pedidos do cliente | 200 |
| POST | `/orders` | Cria um pedido pendente, com os preços atuais | 201 |
| GET | `/orders` | Lista. Filtros: `customerId`, `status`, `from`, `to` | 200 |
| GET | `/orders/{id}` | Consulta com os itens | 200 |
| POST | `/orders/{id}/confirm` | Confirma e baixa o estoque | 200 |
| POST | `/orders/{id}/cancel` | Cancela e estorna, se estava confirmado | 200 |
| POST | `/stock/movements` | Registra entrada (`manualIn`) ou saída (`manualOut`) | 201 |
| GET | `/stock/movements` | Lista. Filtros: `productId`, `type`, `from`, `to` | 200 |
| GET | `/stock/movements/{id}` | Consulta | 200 |
| GET | `/addresses/zip/{cep}` | Consulta um endereço no ViaCEP | 200 |

- **Paginação:** toda lista aceita `page` (padrão 1) e `pageSize` (padrão 20, máximo 100).
- **Datas:** ISO 8601. `from` entra no intervalo e `to` fica de fora. Sem fuso, vale UTC.
- **Location:** todo POST que cria um registro devolve o endereço dele nesse cabeçalho.

### Formato de erro

Os erros da API seguem `application/problem+json`. O `code` é estável e serve para o programa cliente decidir. O `traceId` é o mesmo do log.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflito com o estado atual",
  "status": 409,
  "detail": "Estoque insuficiente para o produto 2: disponível 0, solicitado 1.",
  "traceId": "824d7885b7b202e336c5c61e6b78de04",
  "code": "insufficient_stock"
}
```

| Status | `code` |
|---|---|
| 400 | `validation_error`, `order_total_overflow`. Trazem também `errors`, com as mensagens por campo |
| 404 | `product_not_found`, `customer_not_found`, `order_not_found`, `stock_movement_not_found`, `zip_code_not_found`, `route_not_found` |
| 405 | `method_not_allowed` |
| 409 | `insufficient_stock`, `stock_limit_exceeded`, `invalid_order_state`, `customer_inactive`, `product_inactive`, `duplicate_sku`, `duplicate_email`, `concurrency_conflict` |
| 413 | `payload_too_large`, acima de 64 KB |
| 415 | `unsupported_media_type` |
| 500 | `internal_error`, sem detalhe da falha |
| 502 e 504 | `address_provider_error` e `address_provider_timeout`, só na consulta de CEP |

Fogem desse formato os endpoints de saúde, em texto puro, e a recusa de um `Host` desconhecido, que responde 400 em HTML.

## Demonstração

Com a API no ar, em outro terminal. Os ids abaixo valem para um banco recém-criado. Se o seu já tem registros, use os ids das respostas. A opção `-i` mostra o status na primeira linha.

**1. Cadastre um cliente e um produto de R$ 2.500,00.** Resultado: 201 nos dois, e o produto com `"stockQuantity":0`.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/customers \
  -H 'Content-Type: application/json' \
  -d '{"name":"Cliente Exemplo","email":"cliente@example.com"}'
curl -i -X POST http://127.0.0.1:5080/api/v1/products \
  -H 'Content-Type: application/json' \
  -d '{"sku":"NOTE-001","name":"Notebook","unitPrice":2500.00}'
```

**2. Registre a entrada de 10 unidades.** Resultado: 201.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/stock/movements \
  -H 'Content-Type: application/json' \
  -d '{"productId":1,"type":"manualIn","quantity":10,"reason":"Estoque inicial"}'
```

**3. Crie um pedido de duas unidades e consulte o produto.** Resultado: pedido com `"status":"pending"` e `"totalAmount":5000.00`. O saldo continua em 10, porque pedido pendente não reserva estoque.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/orders \
  -H 'Content-Type: application/json' \
  -d '{"customerId":1,"items":[{"productId":1,"quantity":2}]}'
curl -i http://127.0.0.1:5080/api/v1/products/1
```

**4. Confirme o pedido.** Resultado: `"status":"confirmed"` e saldo 8.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/orders/1/confirm
curl -i http://127.0.0.1:5080/api/v1/products/1
```

**5. Confirme de novo.** Resultado: 409 com `"code":"invalid_order_state"` e nenhuma baixa nova.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/orders/1/confirm
```

**6. Cancele e veja o histórico.** Resultado: `"status":"canceled"` e três movimentos, do mais recente ao mais antigo: `orderReversal` de 2, `orderOut` de 2 e `manualIn` de 10. O saldo volta a 10.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/orders/1/cancel
curl -i 'http://127.0.0.1:5080/api/v1/stock/movements?productId=1'
```

**7. Tente confirmar um pedido em que só um dos itens tem estoque.** Resultado: a confirmação responde 409 com `"code":"insufficient_stock"`, e o produto 1 continua com saldo 10. Não há baixa parcial.

```bash
curl -i -X POST http://127.0.0.1:5080/api/v1/products \
  -H 'Content-Type: application/json' \
  -d '{"sku":"MOUSE-001","name":"Mouse","unitPrice":80.00}'
curl -i -X POST http://127.0.0.1:5080/api/v1/orders \
  -H 'Content-Type: application/json' \
  -d '{"customerId":1,"items":[{"productId":1,"quantity":1},{"productId":2,"quantity":1}]}'
curl -i -X POST http://127.0.0.1:5080/api/v1/orders/2/confirm
curl -i http://127.0.0.1:5080/api/v1/products/1
```

**8. Aumente o preço do produto e consulte o pedido.** Resultado: o produto passa a 2700.00, e o pedido mantém `"unitPrice":2500.00` e `"totalAmount":2580.00`.

```bash
curl -i -X PUT http://127.0.0.1:5080/api/v1/products/1 \
  -H 'Content-Type: application/json' \
  -d '{"sku":"NOTE-001","name":"Notebook","unitPrice":2700.00}'
curl -i http://127.0.0.1:5080/api/v1/orders/2
```

**9. Rode um grupo de testes de domínio e o de concorrência.** Resultado: todos aprovados. O segundo exige o `.env` carregado neste terminal.

```bash
dotnet test tests/StockFlow.UnitTests --filter "FullyQualifiedName~OrderConfirmationTests"
dotnet test tests/StockFlow.IntegrationTests --filter "FullyQualifiedName~ConcurrencyTests"
```

## Limitações

**Segurança**

- **Sem autenticação.** Quem alcança a API lê e altera tudo. Ela escuta só em `127.0.0.1` e deve continuar assim: nada de túnel, proxy público ou encaminhamento de porta. Use apenas dados fictícios.
- **`TrustServerCertificate=True` só é aceitável em loopback.** A connection string do `.env.example` aceita qualquer certificado. Com o banco em outra máquina, use um certificado válido e remova a opção.
- **CEP no log.** O CEP consultado pode aparecer no log, só no campo `RequestPath`. Acontece quando a consulta ao provedor falha.

**Comportamento da API**

- **Repetir um POST de pedido ou de movimento cria outro registro.** Não há chave de idempotência. Se a conexão cair no meio, consulte antes de repetir, porque a gravação pode ter ocorrido.
- **Edição simultânea de cliente: vale a última.** Produtos e pedidos têm controle de versão e respondem 409. Clientes não têm.
- **O bairro não é gravado no cliente.** A consulta de CEP devolve `neighborhood`, mas o cadastro não tem esse campo.
- **Campo desconhecido no JSON responde 400.** Vale também para `neighborhood` no cadastro e para o corpo de um GET reenviado em um PUT.
- **O `+` do fuso vira `%2B` na query.** Use `from=2026-01-10T00:00:00%2B03:00`. Horário sem segundos, como `12:00Z`, responde 400.
- **Filtro de texto ou booleano repetido na query usa o primeiro valor.** Nos demais filtros, a repetição responde 400.

**Banco e operação**

- **A collation padrão do SQL Server ignora emoji.** Um e-mail com emoji é recusado como duplicado do mesmo endereço sem ele, e um filtro de nome só com emoji devolve todos os registros.
- **O readiness exige `Connect Timeout` menor que 6 segundos.** O `.env.example` usa 5. Com valor maior, ou sem o parâmetro, o 503 continua certo, mas o log mostra só um cancelamento, sem a causa.
- **O readiness não verifica migrations.** Ele responde 200 com o banco vazio.
