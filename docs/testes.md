# Testes

Os comandos e os pré-requisitos estão no [README](../README.md#testes).

- [Estratégia](#estratégia)
- [O que cada suíte cobre](#o-que-cada-suíte-cobre)
- [Concorrência determinística](#concorrência-determinística)
- [Falha no meio da gravação](#falha-no-meio-da-gravação)
- [Roteiro manual pelo Swagger](#roteiro-manual-pelo-swagger)
- [Problemas encontrados e corrigidos](#problemas-encontrados-e-corrigidos)
- [O que não está coberto](#o-que-não-está-coberto)

## Estratégia

| Suíte | Testes | Depende de | O que prova |
|---|---|---|---|
| `StockFlow.UnitTests` | 464 | Nada | Regras, ordem das validações, tradução de erros e leitura da entrada |
| `StockFlow.IntegrationTests` | 267 | SQL Server do Compose | A API inteira, por HTTP, até o que ficou gravado no banco |

O domínio é testado sem mocks. Os serviços usam persistência falsa escrita no próprio projeto. O que depende do SQL Server só é testado com ele: transação, `rowversion`, constraints, deadlock e rollback. O provedor em memória do EF Core e o SQLite não reproduzem esse comportamento.

A meta é que toda regra crítica tenha um teste. Não há meta de porcentagem de cobertura.

Nos testes de integração:

- O banco é apagado e recriado pelas migrations no início da execução. A suíte recusa nomes que não terminem em `_Tests`.
- Os testes que usam o banco rodam um de cada vez, e cada um começa com as tabelas vazias.
- O relógio é fixo e o ViaCEP é simulado. Nenhum teste acessa a internet.
- Nas recusas, o teste compara o conteúdo de todas as tabelas antes e depois. Não basta conferir o status.
- Ao fim de cada teste com banco, o saldo de todos os produtos é comparado com a soma dos movimentos, e cada pedido, com as baixas e os estornos que deveria ter.

## O que cada suíte cobre

### Unitários

| Pasta | Cobertura |
|---|---|
| `Domain` | Preço, SKU, e-mail, CEP e UF. Saldo e seus limites. Total do pedido. Confirmação e cancelamento, com a ordem dos erros e sem alteração parcial |
| `Application` | Uma gravação por operação, nenhuma em caso de erro, eventos de log e ausência de dados pessoais |
| `Api` | JSON estrito, datas, enums e inteiros da query, formato dos erros e limites configurados |
| `Infrastructure` | Tradução dos erros do SQL Server, respostas do ViaCEP e registro das dependências |

### Integração

| Pasta | Cobertura |
|---|---|
| `Resources` | Os 20 endpoints: sucesso, recusas, filtros e o mesmo registro igual no POST, no GET e na lista |
| `Transactions` | Concorrência, rollback, constraints e migrations |
| `Http` | Contrato de erro, paginação, intervalo de datas e log sem dados pessoais |
| `Operations` | Saúde com e sem banco, inicialização sem configuração, limite de 64 KB e documento OpenAPI |

## Concorrência determinística

Disparar várias requisições ao mesmo tempo não garante uma disputa. Se uma terminar antes de a outra ler, o teste passa sem provar nada. Por isso, a suíte controla o instante da gravação com um interceptor do EF Core, que age logo antes de cada `SaveChanges`. O código da aplicação não muda.

**Encontro.** Cada requisição lê os dados e para antes de gravar. Quando todas chegam a esse ponto, são liberadas juntas. Todas leram a mesma versão, então o resultado tem de ser um sucesso e 409 para as demais. O teste também confere que todas chegaram ao encontro.

**Espera da primeira.** A primeira requisição para antes de gravar. Outra operação completa acontece nesse intervalo. Só então a primeira é liberada e deve receber 409.

**Deadlock provocado.** Uma conexão separada bloqueia o segundo produto do pedido e espera a confirmação ficar presa nele. Depois pede o primeiro produto, que a confirmação já bloqueou. Com prioridade maior, ela faz do SQL Server encerrar a confirmação, que deve responder 409 sem efeito e funcionar na repetição.

| Cenário | Resultado exigido |
|---|---|
| Dois pedidos pela última unidade | Um confirmado, um 409, saldo zero |
| 10 confirmações do mesmo pedido | Uma baixa por item |
| 10 cancelamentos do mesmo pedido confirmado | Um estorno por item |
| Confirmar e cancelar o mesmo pedido | Só uma das ações vale, com saldo coerente |
| Preço alterado durante a confirmação | 409, sem nova tentativa |
| Saída manual contra confirmação | Só uma leva a última unidade |
| 10 cadastros do mesmo SKU ou e-mail | Um registro |

Um teste adicional dispara 40 operações variadas sem coordenação. Ele aceita apenas sucesso ou 409 e exige saldo igual ao histórico no fim.

## Falha no meio da gravação

Para provar o rollback, o teste cria no banco uma constraint temporária que recusa o movimento do segundo produto do pedido. A falha é real e ocorre dentro do `SaveChanges`. A API deve responder 500 sem detalhe, e todas as tabelas devem ficar idênticas. Removida a constraint, a mesma operação funciona.

O teste também exige um único registro de nível Error, com o mesmo `traceId` da resposta.

## Roteiro manual pelo Swagger

Com a API em execução, abra `http://127.0.0.1:5080/swagger`. Em cada operação, use **Try it out**, preencha e clique em **Execute**. Os corpos dos passos 1 a 8 são os da [demonstração do README](../README.md#demonstração).

| Passo | Operação | Resultado esperado |
|---|---|---|
| 1 | `POST /customers` e `POST /products` | 201, saldo 0 |
| 2 | `POST /stock/movements` com `manualIn` de 10 | 201 |
| 3 | `POST /orders` com 2 unidades, `GET /products/{id}` | `pending`, total 5000.00, saldo 10 |
| 4 | `POST /orders/{id}/confirm`, `GET /products/{id}` | `confirmed`, saldo 8 |
| 5 | `POST /orders/{id}/confirm` de novo | 409 `invalid_order_state` |
| 6 | `POST /orders/{id}/cancel`, `GET /stock/movements` | `canceled`, saldo 10, movimento `orderReversal` |
| 7 | Confirmar pedido com um item sem estoque | 409 `insufficient_stock`, nenhum saldo alterado |
| 8 | `PUT /products/{id}` com outro preço, `GET /orders/{id}` | Preço e total do pedido mantidos |
| 9 | `POST /products` com `"sku":"note-001"` | 409 `duplicate_sku` |
| 10 | `POST /products` com `"unitPrice":10.001` | 400 em `unitPrice` |
| 11 | `POST /orders` com `"quantity":0` em um item | 400 em `items`, com o id do produto |
| 12 | `POST /orders` com `unitPrice` no item | 400 em `items[0].unitPrice` |
| 13 | `POST /stock/movements` com `"type":"orderOut"` | 400 em `type` |
| 14 | `PATCH /products/{id}/status` com `false`, depois `POST /orders` | 409 `product_inactive` |
| 15 | `GET /orders` com `from` igual a `01/02/2026` | 400 em `from` |

**Execução registrada:** em 24/12/2026, todos os passos foram executados com `curl` contra a API e o SQL Server do Compose, com os resultados da tabela. O uso da interface em um navegador não foi testado. Por HTTP, a página do Swagger e o documento OpenAPI responderam 200.

## Problemas encontrados e corrigidos

Encontrados na revisão da primeira versão.

| Problema | Causa | Teste que protege |
|---|---|---|
| `GET /orders?query=1&status=xpto` respondia 200 com todos os pedidos | O parâmetro da action se chamava `query`. Com essa chave na URL, o ASP.NET Core a adotava como prefixo e ignorava filtros e paginação | `QueryBindingTests` e `ListingTests.List_ParameterCalledQuery_KeepsTheValidation` |
| `/products/0x1` era lido como produto 1 | O binder padrão de inteiros aceita hexadecimal | `StrictQueryModelBinderTests` e `ErrorContractTests.AnyRoute_IdOutsideTheFormat_IsRejected` |
| Um campo `erro` malformado do ViaCEP causava 500 | O valor era convertido para texto fora do trecho que trata JSON inválido | `AddressesTests.GetByZipCode_UnusableResponse_IsProviderFailure` |
| Com o banco fora do ar, o log do readiness mostrava só um cancelamento | A verificação era cancelada em 3 s, antes dos 5 s do `Connect Timeout`. O limite passou a 6 s | `OfflineHealthTests` |
| Uma falha de leitura gerava até três registros de erro | O EF Core registrava a mesma exceção que o tratador da API já registra | `PersistenceRegistrationTests` e `OfflineReadTests` |
| Quantidade inválida em um pedido não dizia qual item falhou | A regra usava a mensagem genérica do movimento manual | `OrdersTests.Create_InvalidQuantityInOneItem_NamesTheProduct` |
| O OpenAPI anunciava tipos de movimento que o POST recusa, e valores monetários como `double` | O contrato gerado refletia o enum inteiro e o formato padrão de `decimal` | `OpenApiTests.Development_ManualMovement_AcceptsOnlyManualTypes` e `Development_Money_IsNotDescribedAsFloatingPoint` |
| Trocar dois campos de endereço na consulta passaria nos testes unitários | O dublê usava a mesma conversão que deveria verificar. Era uma lacuna de teste, não um defeito em uso | `ProjectionTests` |
| `dotnet run` iniciava com um aviso de endereço duplicado | O endereço estava no `appsettings.json` e no `launchSettings.json` | Sem teste automático. Conferido no log de inicialização |

## O que não está coberto

- O workflow do GitHub Actions ainda não foi executado no GitHub.
- A interface do Swagger não foi testada em navegador.
- O ViaCEP real só foi consultado manualmente.
- Não há teste de queda de conexão durante o commit, de backup e restauração, nem de carga.
