# Diagnóstico

Como ir de um erro na resposta até a causa. Os comandos partem da raiz do repositório, com o `.env` carregado, como no [README](../README.md#passo-a-passo).

- [Começo comum](#começo-comum)
- [409](#409)
- [500](#500)
- [502 e 504 na consulta de CEP](#502-e-504-na-consulta-de-cep)
- [Readiness em 503](#readiness-em-503)
- [Consultas ao banco](#consultas-ao-banco)

## Começo comum

**1. Guarde o log em arquivo ao iniciar a API.** O Git ignora `*.log`.

```bash
dotnet run --project src/StockFlow.Api | tee stockflow.log
```

**2. Copie o `traceId` e o `code` da resposta e busque o `traceId` no log.**

```bash
grep 'COLE_O_TRACE_ID' stockflow.log
```

Cada linha é um JSON. O evento é identificado pelo número em `EventId`. O nome dele não aparece, e as letras acentuadas saem escapadas (`ç` vira `\u00E7`). Por isso, busque por `traceId` ou por número, não pelo texto da mensagem.

| `EventId` | Nível | Significado |
|---|---|---|
| 1001, 1002, 1003 | Information | Produto criado, alterado, com status mudado |
| 1101, 1102, 1103 | Information | Cliente criado, alterado, com status mudado |
| 1201, 1202, 1203 | Information | Pedido criado, confirmado, cancelado |
| 1301 | Information | Movimento manual registrado, com o saldo resultante |
| 2001, 2002 | Warning | Falha e tempo esgotado no provedor de CEP |
| 3001 | Information | Regra de negócio recusou a operação (409) |
| 3002 | Warning | Conflito de concorrência (409) |
| 3003 | Error | Falha inesperada (500), com a exceção completa |
| 104 | Error | Readiness falhou |
| 20004 | Error | O EF Core não conseguiu abrir a conexão. Informa servidor e banco |

Respostas 400, 404, 405, 413 e 415 não geram evento próprio. A resposta já diz o campo, o recurso ou o limite.

## 409

Comece pelo `code` da resposta.

### `concurrency_conflict`

Outra requisição alterou o mesmo pedido ou produto entre a leitura e a gravação. Nada foi gravado.

1. Consulte o recurso com GET.
2. Se o estado já é o desejado, não há o que fazer. Se não é, decida se a ação ainda faz sentido e repita.
3. Se o erro aparece sem nenhuma requisição simultânea, trate como defeito e reproduza com um teste.

O deadlock do SQL Server (erro 1205) também responde `concurrency_conflict` e gera o mesmo evento 3002. Para saber se foi esse o caso, compare o horário com os [deadlocks registrados pelo banco](#deadlocks-recentes).

### `invalid_order_state`

Em geral é uma ação repetida. Procure os eventos 1202 e 1203 do mesmo pedido.

```bash
grep -E '"EventId":(1202|1203),' stockflow.log
```

### `insufficient_stock`

O texto do erro traz o saldo disponível e o solicitado. Se o saldo parecer errado, rode a consulta [saldo contra histórico](#saldo-contra-histórico). Qualquer linha no resultado indica defeito grave: saldo e movimentos deveriam mudar sempre juntos.

### `duplicate_sku` e `duplicate_email`

O registro existente pode estar inativo, e as listas mostram ativos e inativos.

- **SKU:** `GET /api/v1/products?sku=...` faz busca exata.
- **E-mail:** não há filtro por e-mail na API. Lembre que o banco ignora maiúsculas e emoji.

### `customer_inactive`, `product_inactive` e `stock_limit_exceeded`

O texto do erro traz o id do registro. Reative com `PATCH .../status` ou, no caso do limite, corrija o saldo com uma saída manual.

## 500

A resposta traz só o `traceId`. A exceção está no evento 3003. Para contar falhas, conte esse evento, e não as linhas de nível Error: com o banco inacessível, uma única requisição gera também o 20004.

```bash
grep -c '"EventId":3003,' stockflow.log
```

Procure `Error Number` na exceção:

```bash
grep '"EventId":3003,' stockflow.log | grep -oE 'Error Number:-?[0-9]+' | sort | uniq -c
```

| Número | Causa provável | O que fazer |
|---|---|---|
| 4060 | O banco não existe | Aplicar as migrations |
| 207, 208 | Falta uma coluna ou tabela | Listar as migrations e aplicar as marcadas com `(Pending)` |
| 18456 | Login recusado | Conferir a senha. Um volume antigo mantém a senha com que foi criado |
| -2 | O comando passou de 15 segundos | Procurar [bloqueios](#bloqueios-em-andamento) ou consulta sem índice |
| 547 | `CHECK` ou chave estrangeira violada | Falta uma validação no domínio. A mensagem traz o nome da constraint |
| 2601, 2627 | Índice único sem tradução | Incluir o índice em `DatabaseErrorTranslator` |
| Nenhum número | Falha de rede: servidor parado, endereço ou porta errados | Seguir [Readiness em 503](#readiness-em-503) |

```bash
dotnet ef migrations list --project src/StockFlow.Infrastructure --startup-project src/StockFlow.Api
```

A mensagem do 4060 também termina em `Login failed`, embora a senha esteja certa. Guie-se pelo número.

A falha de rede não traz `Error Number`, e o texto dela muda com o idioma do sistema. Reconheça pelo tipo `SqlException` e pelo evento 20004 com o mesmo `traceId`.

O erro 1205 não aparece aqui: ele responde [409](#concurrency_conflict).

Uma resposta 500 sem evento 3003 indica defeito no tratador de erros.

## 502 e 504 na consulta de CEP

| Status | Evento | O que olhar |
|---|---|---|
| 504 | 2002 | `ElapsedMs` e `TimeoutMs`. O limite padrão é de 5 segundos |
| 502 | 2001 | `Reason` |

| `Reason` | Significado |
|---|---|
| `network_error` | DNS, rede, TLS, ou resposta acima de 64 KB |
| `status_code` | O provedor respondeu com erro. O status está em `UpstreamStatusCode` |
| `invalid_json` | A resposta não tem o formato esperado, ou veio sem cidade ou UF |

Compare com uma chamada direta:

```bash
curl -m 5 https://viacep.com.br/ws/01001000/json/
```

Se ela funciona e a API não, o problema é local: proxy, DNS ou certificado. Enquanto isso, informe o endereço manualmente. O cadastro não depende do provedor.

## Readiness em 503

**1. A API responde?**

```bash
curl -i http://127.0.0.1:5080/health
```

Se não responde, o problema é a API, não o banco. Veja o que ela escreveu no terminal ao iniciar.

**2. O contêiner está saudável?**

```bash
docker compose ps
docker compose logs --tail 50 sqlserver
```

Procure `healthy` na primeira saída. Se não estiver, as causas comuns são memória insuficiente e senha fora da política do SQL Server.

**3. Contêiner saudável e readiness ainda em 503?** Leia o evento 104.

```bash
grep '"EventId":104,' stockflow.log | tail -1
```

| O que aparece | Causa |
|---|---|
| `Error Number:4060` ou `Error Number:18456` | Banco inexistente ou login recusado. Use a tabela do [500](#500) |
| `SqlException` sem número | Rede. Confira servidor e porta no evento 20004 |
| `TaskCanceledException` | A verificação foi cancelada aos 6 segundos, antes de a conexão desistir. Defina `Connect Timeout=5` na connection string e repita |

**4. Espere alguns segundos depois de corrigir.** O pool de conexões repete o último erro por um intervalo que começa em 5 segundos e pode chegar a um minuto.

**5. Confirme a recuperação com uma consulta real.** O readiness só executa `SELECT 1` e responde 200 mesmo sem as tabelas.

```bash
curl -i http://127.0.0.1:5080/health/ready
curl -i http://127.0.0.1:5080/api/v1/products
```

## Consultas ao banco

Defina esta função no terminal. Ela executa a consulta dentro do contêiner, sem expor a senha. As três consultas abaixo só leem dados.

```bash
consulta() {
  docker compose exec -T sqlserver bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -S 127.0.0.1 -U sa -C -W -d StockFlow -Q "$0"' "$1"
}
```

### Saldo contra histórico

Lista os produtos em que o saldo difere da soma dos movimentos. O esperado é nenhuma linha.

```bash
consulta "SELECT p.Id, p.StockQuantity, COALESCE(h.Balance, 0) AS HistoryBalance
FROM Products p
LEFT JOIN (
    SELECT ProductId, SUM(CAST(IIF(Type IN ('ManualIn', 'OrderReversal'), Quantity, -Quantity) AS bigint)) AS Balance
    FROM StockMovements
    GROUP BY ProductId
) h ON h.ProductId = p.Id
WHERE p.StockQuantity <> COALESCE(h.Balance, 0)"
```

### Bloqueios em andamento

Mostra quem está esperando e quem segura o bloqueio. Rode enquanto a requisição está parada.

```bash
consulta "SELECT session_id, blocking_session_id, wait_type, wait_time FROM sys.dm_exec_requests WHERE blocking_session_id <> 0"
```

### Deadlocks recentes

Os horários estão em UTC, como os do log. Os testes de integração provocam um deadlock de propósito e aparecem nesta lista.

```bash
consulta "SELECT TOP 5 timestamp_utc FROM sys.fn_xe_file_target_read_file('system_health*.xel', NULL, NULL, NULL)
WHERE object_name = 'xml_deadlock_report' ORDER BY timestamp_utc DESC"
```
