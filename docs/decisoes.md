# Decisões técnicas

Cada registro diz o que foi decidido, por quê e o que se perdeu com a escolha. Para rodar o projeto, veja o [README](../README.md).

- [Arquitetura](#arquitetura): 1 a 4
- [Pedidos e estoque](#pedidos-e-estoque): 5 a 11
- [Contrato HTTP](#contrato-http): 12 a 15
- [Banco de dados](#banco-de-dados): 16 a 19
- [Integração e operação](#integração-e-operação): 20 a 25

## Arquitetura

### 1. Um monólito em quatro projetos

**Decisão.** Uma API e um banco, separados em Domain, Application, Infrastructure e Api. O Domain não depende de nada, e o compilador impede que ele passe a depender do EF Core ou do ASP.NET Core sem uma referência explícita.

**Por quê.** Confirmar um pedido altera pedido, produtos e movimentos. Em um só banco, isso cabe em uma transação local. Separar em serviços exigiria coordenar a consistência pela rede, sem nenhum ganho neste tamanho.

**O que se perdeu.** As partes não escalam nem são publicadas separadamente. A separação também tem custo: um campo novo costuma passar por entidade, DTO, contrato e mapeamento.

### 2. Regras dentro das entidades

**Decisão.** `Order.Confirm`, `Order.Cancel` e `Product.AddStock` validam e alteram o próprio estado. Os setters são privados. Os serviços carregam os dados, chamam o domínio e gravam. Os controllers só convertem e delegam.

**Por quê.** Não existe caminho no código que altere o saldo sem gerar um movimento. As regras são testadas sem banco e sem mocks.

**O que se perdeu.** O domínio precisa receber tudo carregado. Um pedido sem os itens é erro de programação e lança exceção, em vez de ser confirmado sem baixa.

### 3. Interfaces por caso de uso, sem repositório genérico

**Decisão.** Cada interface de persistência expõe só as operações que os serviços usam. Nenhuma devolve `IQueryable`. As consultas projetam direto para DTOs.

**Por quê.** O `DbContext` já é uma unidade de trabalho com repositórios. Um repositório genérico repetiria seus métodos e deixaria consultas se espalharem pela aplicação.

**O que se perdeu.** Uma consulta nova exige um método novo. O mapeamento para DTO existe em dois lugares, na consulta e na conversão da entidade recém-gravada. Um teste compara as duas saídas campo a campo.

### 4. Poucas bibliotecas

**Decisão.** Sem MediatR, AutoMapper, FluentValidation, Moq nem biblioteca de log. Os testes usam dublês escritos no próprio projeto.

**Por quê.** Os casos de uso são poucos. Chamadas diretas são mais fáceis de seguir do que uma camada de despacho.

**O que se perdeu.** Há mais código próprio para manter, como a conversão entre tipos e os binders de query.

## Pedidos e estoque

### 5. Um único `SaveChanges` por operação

**Decisão.** Confirmar e cancelar gravam pedido, saldos e movimentos em uma só chamada, sem abrir transação explícita.

**Por quê.** O EF Core envolve cada `SaveChanges` em uma transação. Se qualquer comando falha, nada fica gravado. Não sobra código de `BEGIN` e `COMMIT` para errar.

**O que se perdeu.** A garantia depende de manter uma chamada só. Dividir a gravação em duas quebraria a atomicidade, e por isso há testes que provocam uma falha no meio dela.

### 6. Concorrência otimista com `RowVersion`

**Decisão.** Produtos e pedidos têm uma coluna `rowversion`. A gravação só vale se a versão lida ainda for a atual. Na entidade ela não aparece: é uma propriedade sombra do EF Core.

**Por quê.** Duas confirmações disputando a última unidade leem o mesmo saldo. Sem a versão, as duas gravariam. Um lock em memória não protegeria um segundo processo, e um lock no banco seguraria a linha durante toda a requisição.

**O que se perdeu.** Quem perde a disputa recebe 409 mesmo quando ainda havia saldo para os dois. Mudar o preço de um produto também derruba uma confirmação simultânea dele.

### 7. Conflito responde 409, sem nova tentativa

**Decisão.** A API não repete a operação sozinha. Um deadlock do SQL Server (erro 1205) recebe o mesmo tratamento: `concurrency_conflict`.

**Por quê.** O estado mudou depois da leitura. Quem chamou deve consultar e decidir se a ação ainda faz sentido. No deadlock, o banco já desfez a transação, e repetir é seguro para quem chama.

**O que se perdeu.** Quem consome a API precisa tratar o 409. O log não separa deadlock de conflito de versão; o [diagnóstico](diagnostico.md#concurrency_conflict) mostra como distinguir.

### 8. Índice único contra baixa duplicada

**Decisão.** `StockMovements` tem um índice único em pedido, produto e tipo, só para movimentos de pedido.

**Por quê.** O `RowVersion` protege o fluxo da aplicação. O índice garante no banco que nenhum caminho grave duas baixas ou dois estornos do mesmo item.

**O que se perdeu.** É mais um índice a manter em cada gravação. Baixas parciais do mesmo item, se um dia existirem, exigirão rever essa regra.

### 9. Pedido pendente não reserva estoque

**Decisão.** Criar um pedido não altera o saldo. A disponibilidade é verificada na confirmação.

**Por quê.** Reservar exigiria prazo de validade, liberação automática e um segundo saldo.

**O que se perdeu.** Um pedido pode ser aceito e depois recusado por falta de estoque.

### 10. Preço copiado para o item

**Decisão.** O item guarda o preço do momento da criação, lido do banco. O total é calculado pelo servidor. Um preço enviado no pedido é recusado com 400.

**Por quê.** Mudar o preço de um produto não pode alterar pedidos existentes, e o cliente da API não define quanto paga.

**O que se perdeu.** O preço fica repetido em cada item. Um pedido pendente antigo é confirmado com o preço antigo.

### 11. Saldo gravado junto com o histórico

**Decisão.** `Products.StockQuantity` guarda o saldo atual, e `StockMovements` guarda cada movimento. Os dois mudam na mesma transação. Movimentos não são editados nem apagados pela API.

**Por quê.** Ler o saldo não exige somar o histórico, e o histórico explica como se chegou a ele.

**O que se perdeu.** A informação é redundante e poderia divergir. Ao fim de cada teste de integração, a suíte compara o saldo de todos os produtos com a soma dos movimentos.

## Contrato HTTP

### 12. Entrada estrita

**Decisão.** Respondem 400: propriedade desconhecida ou repetida no JSON, número enviado como texto, enum enviado como número e preço com mais de duas casas. Nada é arredondado nem ignorado.

**Por quê.** Um campo com nome errado, se ignorado, vira um dado perdido com resposta de sucesso.

**O que se perdeu.** O contrato é menos tolerante. Um cliente que envie campos a mais precisa ser corrigido, e não dá para reenviar em um PUT o corpo recebido em um GET.

### 13. Leitura própria dos parâmetros de query

**Decisão.** Datas, enums e inteiros da query passam por binders próprios.

**Por quê.** O padrão do ASP.NET Core aceita `status=1`, lê `0x1` como 1 e entende `01/02/2026` como 2 de janeiro. Um filtro mal entendido devolve dados errados com status 200.

**O que se perdeu.** São cinco classes pequenas a manter. Texto e booleano continuam no padrão, que usa o primeiro valor quando o parâmetro se repete.

### 14. Erros com `code` estável e `traceId`

**Decisão.** Os erros seguem o ProblemDetails, com um `code` em snake_case e o `traceId` da requisição. Falhas inesperadas não trazem detalhe na resposta.

**Por quê.** O programa cliente decide pelo `code`, sem depender do texto. Quem opera encontra a causa no log pelo `traceId`.

**O que se perdeu.** Os códigos passam a fazer parte do contrato: renomear um deles quebra clientes.

### 15. Sem autenticação, só em loopback

**Decisão.** A API não tem login. O endereço de escuta é fixo em `127.0.0.1`, e só os hosts `localhost` e `127.0.0.1` são aceitos.

**Por quê.** O foco é o domínio e a consistência dos dados. Uma autenticação pela metade daria falsa segurança.

**O que se perdeu.** O projeto não pode ser publicado como está, e a restrição de rede não substitui autenticação.

## Banco de dados

### 16. Duplicidade detectada pelo índice único

**Decisão.** SKU e e-mail repetidos são recusados pelo banco. A API identifica o caso pelo número do erro (2601 ou 2627) e pelo nome do índice, e responde 409. Outras falhas do banco continuam 500.

**Por quê.** Consultar antes de gravar deixa uma janela em que dois cadastros simultâneos passam. O índice não deixa.

**O que se perdeu.** A tradução depende do nome do índice na mensagem do SQL Server. Trocar de banco exigiria outra tradução.

### 17. Regras repetidas em constraints

**Decisão.** Saldo não negativo, quantidades e preços positivos, status válidos e a coerência de cada tipo de movimento também são `CHECK` no banco. Nenhuma chave estrangeira apaga em cascata.

**Por quê.** O domínio protege quem passa pela API. As constraints protegem de um script ou de um defeito.

**O que se perdeu.** Algumas regras existem em dois lugares e mudam juntas, com migration.

### 18. Collation padrão do servidor

**Decisão.** O banco usa `SQL_Latin1_General_CP1_CI_AS`, a collation padrão da imagem. Comparações ignoram maiúsculas e diferenciam acentos.

**Por quê.** Atende SKUs, e-mails e nomes em português sem configuração extra.

**O que se perdeu.** Ela ignora emoji: para o índice único, um e-mail com emoji é igual ao mesmo endereço sem ele. Trocar a collation depois de haver dados é mais trabalhoso.

### 19. Sem índice para listas sem filtro

**Decisão.** Há índices para pedidos por cliente e por status e para movimentos por produto, todos com a data. Não há índice só em `CreatedAt`.

**Por quê.** Em uma medição única com 50 mil pedidos, o índice reduziu a primeira página sem filtro de 22 ms para menos de 1 ms. Na página 2000, porém, as leituras subiram de 580 para 115 mil, e a contagem total continuou lendo um índice inteiro.

**O que se perdeu.** Listar tudo sem filtro lê a tabela inteira. Vale medir de novo se ela crescer muito.

## Integração e operação

### 20. CEP como consulta auxiliar

**Decisão.** A consulta ao ViaCEP é um endpoint separado, com URL fixa no código e limite de 5 segundos. O cadastro de cliente não depende dela. Falha do provedor vira 502, e demora vira 504.

**Por quê.** Um serviço externo fora do ar não pode impedir um cadastro. A URL fixa evita que uma configuração errada aponte a API para outro servidor.

**O que se perdeu.** Não há nova tentativa nem cache. Quem usa a API copia o endereço para o cadastro, e o bairro não tem campo correspondente.

### 21. Cliente sem controle de versão

**Decisão.** Só produtos e pedidos têm `RowVersion`.

**Por quê.** São eles que participam do estoque. Dados cadastrais de cliente não afetam saldo nem total.

**O que se perdeu.** Em duas edições simultâneas do mesmo cliente, vale a última, sem aviso.

### 22. Migrations aplicadas por comando

**Decisão.** A API não altera o banco ao iniciar. As migrations são aplicadas com `dotnet ef database update`.

**Por quê.** Mudança de esquema é um passo consciente, com erro visível. Iniciar a API nunca muda dados.

**O que se perdeu.** É um comando a mais na instalação. Se for esquecido, a API sobe e as consultas respondem 500.

### 23. Saúde em dois endpoints

**Decisão.** `/health` só diz que o processo responde. `/health/ready` executa `SELECT 1`, com limite de 6 segundos, acima dos 5 do `Connect Timeout`.

**Por quê.** Banco fora do ar não significa API travada. A folga entre os dois tempos permite que o erro de conexão chegue ao log antes do cancelamento.

**O que se perdeu.** Com o banco inacessível, o 503 pode levar mais de 5 segundos. O readiness não percebe migrations pendentes.

### 24. Log sem dados pessoais

**Decisão.** Os eventos registram ids, quantidades e códigos. Nome, e-mail, endereço, motivo e filtros não são registrados. O log do cliente HTTP do ViaCEP está desligado.

**Por quê.** O log costuma ter mais leitores e vida mais longa do que o banco.

**O que se perdeu.** Um erro de duplicidade não diz qual foi o valor. O CEP ainda pode aparecer no campo `RequestPath`, porque faz parte da URL.

### 25. Testes de integração com SQL Server real

**Decisão.** A suíte usa o SQL Server do Compose, com o banco criado pelas migrations. Não usa o provedor em memória nem SQLite.

**Por quê.** `rowversion`, índices filtrados, `CHECK`, deadlock e rollback são o centro do projeto, e os substitutos não os reproduzem do mesmo jeito.

**O que se perdeu.** Os testes de integração exigem Docker e demoram mais do que os unitários. Os detalhes estão em [Testes](testes.md).
