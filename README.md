# Primora — Ambiente de backend

Ambiente local para ASP.NET Core Web API (.NET 10), C#, EF Core e PostgreSQL. Decisão inicial: cada unidade representa um tenant. O frontend permanece em uma pasta e repositório separados.

## Ferramentas

- .NET SDK 10.0.403, fixado em global.json com atualização de patch permitida.
- Runtime ASP.NET Core 10.0.14.
- Ferramenta local dotnet-ef 10.0.14, registrada em dotnet-tools.json.
- PostgreSQL 18.6 no Docker Desktop, com imagem fixada pelo digest no compose.yaml.
- Visual Studio Community 2026 18.11.3 com carga ASP.NET e desenvolvimento Web: D:\Desenvolvimento\VisualStudio\2026\Community.
- Certificado HTTPS de desenvolvimento de localhost configurado.

## Banco local

| Campo | Valor |
| --- | --- |
| Servidor | 127.0.0.1 |
| Porta | 5433 |
| Banco | primora |
| Usuário da aplicação | primora_app |
| Contêiner | primora-postgres |
| Volume persistente | primora_postgres_data |

As senhas aleatórias ficam em .secrets/, com acesso restrito ao usuário do Windows e SYSTEM. Não publique essa pasta. A senha de primora_app está em .secrets/primora_app_password; a de administração está em .secrets/postgres_admin_password. Não há senha em compose.yaml.

O usuário primora_app não é superusuário, não cria bancos nem usuários e é proprietário apenas do banco Primora para permitir migrations locais. Ao preparar produção, separar as credenciais de migrations e de execução da API.

## Comandos de uso

Abra um novo terminal PowerShell nesta pasta:

```powershell
docker compose up -d --wait
docker compose ps
dotnet --version
dotnet tool restore
dotnet ef --version
```

Para carregar a conexão e o ambiente Development no terminal atual, sem exibir a senha:

```powershell
. .\scripts\Set-PrimoraEnvironment.ps1
```

O comando define ConnectionStrings__Primora, que o ASP.NET Core pode ler como ConnectionStrings:Primora. Execute-o no terminal em que iniciar a futura API. Para iniciar pela interface do Visual Studio, será necessário configurar a mesma conexão em User Secrets do futuro projeto Web, sem gravá-la em appsettings versionado.

Para abrir um console SQL administrativo dentro do contêiner:

```powershell
docker compose exec postgres psql -U primora_admin -d primora
```

Para interromper o banco mantendo os dados:

```powershell
docker compose stop
```

Para reiniciar:

```powershell
docker compose start
```

O volume preserva os dados após parar ou recriar o contêiner. Não remova o volume para uma parada normal. Os scripts de infra/postgres/init rodam somente na primeira inicialização de um volume vazio; alterar o arquivo de senha não altera automaticamente a senha já gravada no banco.

## Validação do ambiente

A pasta .checks/ contém somente uma aplicação temporária de diagnóstico, ignorada pelo Git: não é a implementação da API do Primora. Ela usa EF Core 10.0.14, Npgsql.EntityFrameworkCore.PostgreSQL 10.0.3 e o banco local para executar SELECT 1 e verificar HTTP/HTTPS. Não cria tabelas nem importa dados.

```powershell
. .\scripts\Set-PrimoraEnvironment.ps1
dotnet run --project .checks/EnvironmentCheck/EnvironmentCheck.csproj --no-launch-profile --urls 'https://localhost:7246;http://127.0.0.1:5246'
```

Confira /health no endereço informado. Essa aplicação não precisa permanecer em execução após a validação.

## Planejamento registrado na preparação do ambiente

Criar a solução e os projetos da API, domínio, aplicação, infraestrutura e importador; implementar migrations e contratos aprovados. Nenhum repositório Git ou remoto foi criado nesta preparação. Não há tabelas de negócio, autenticação, importação do JSON nem alteração no frontend.

Validações concluídas: build pelo SDK e pelo MSBuild do Visual Studio; ferramenta EF; conexão e SELECT 1 pelo EF/Npgsql; HTTP e HTTPS com certificado confiável; PostgreSQL saudável sem tabelas de negócio. Instaladores concluídos com sucesso e sem solicitação de reinicialização.


## Etapa 1 — Estrutura HTTP e instruções de execução

A solução `Primora.slnx` está implementada em .NET 10. Os arquivos e comandos anteriores documentam o ambiente preparado; esta seção descreve a API definitiva. Tenant significa unidade nesta fase. A modelagem e a migration da Etapa 2 estão descritas ao final deste documento. A importação oficial foi implementada na Etapa 3, descrita ao final; autenticação ainda não está implementada.

### Projetos e referências

```text
Primora.slnx
src/
  Primora.Api/               Controllers, contratos HTTP, OpenAPI e erros
  Primora.Application/       Casos de uso, contratos e interfaces
  Primora.Domain/            Entidades e regras de integridade
  Primora.Infrastructure/    DbContext, PostgreSQL e implementações das interfaces
  Primora.Importador/        Executável reservado para importação futura
tests/
  Primora.UnitTests/         Testes do serviço de disponibilidade
  Primora.IntegrationTests/  Inicialização, HTTP, OpenAPI, erros e PostgreSQL real
```

Referências: Application → Domain; Infrastructure → Application e Domain; Api e Importador → Application e Infrastructure. UnitTests → Application; IntegrationTests → Api. Não há dependência circular. Domain não depende de HTTP ou de EF Core.

A injeção de dependência é organizada por `AddApplication()` e `AddInfrastructure()`. `PrimoraDbContext` configura as nove entidades da Etapa 2. A API nunca chama `EnsureCreated`, `Migrate` ou qualquer comando para criar/recriar o banco. O Importador executa a validação e a carga transacional descritas na Etapa 3.

### Configuração e credenciais

A API lê `ConnectionStrings:Primora` por configuração padrão do ASP.NET Core. Não há conexão nem senha em `appsettings.json`, `launchSettings.json` ou código.

Os User Secrets da API já foram configurados para o usuário atual, permitindo iniciar diretamente no Visual Studio. Para configurar novamente a partir da senha protegida existente:

```powershell
.\scripts\Configure-PrimoraUserSecrets.ps1
```

O comando envia a conexão ao armazenamento local de User Secrets pela entrada padrão, sem incluir a senha na linha de comando. Preserve `.secrets/`; ela não deve ser versionada. User Secrets são um recurso local de desenvolvimento, fora do repositório, não um cofre de produção.

Como alternativa para o terminal, o script existente continua válido:

```powershell
. .\scripts\Set-PrimoraEnvironment.ps1
```

Variáveis de ambiente têm precedência sobre User Secrets. Nenhum desses scripts modifica a senha no PostgreSQL. Configuração de conexão ausente impede a inicialização com uma mensagem genérica, sem exibir credenciais.

### Executar pelo terminal

Abra o PowerShell na raiz `C:\Users\Guilherme\Projetos\primora-backend`:

```powershell
docker compose up -d --wait
dotnet restore Primora.slnx
dotnet build Primora.slnx --no-restore
dotnet run --project src/Primora.Api --launch-profile https
```

O perfil `https` disponibiliza `https://localhost:7246` e `http://localhost:5246`. Para executar somente HTTP:

```powershell
dotnet run --project src/Primora.Api --launch-profile http
```

Encerre com `Ctrl+C`. Não execute simultaneamente os dois perfis ou a antiga aplicação de `.checks/` nas mesmas portas. O diagnóstico antigo permanece preservado e não faz parte da solução.

### Executar no Visual Studio

1. Abra `Primora.slnx` no Visual Studio 2026.
2. Defina `Primora.Api` como projeto de inicialização.
3. Selecione o perfil `https`.
4. Confirme que `primora-postgres` está ativo no Docker Desktop.
5. Execute com F5 ou Ctrl+F5. O navegador abrirá `/health`.

Não é necessário copiar a senha para as propriedades do projeto: o perfil Development carrega os User Secrets já preparados. O Importador não deve ser selecionado para iniciar a API.

### Endpoints da etapa 1

| Método e rota | Resultado |
| --- | --- |
| `GET /health` | Consulta real `SELECT 1` via EF Core/Npgsql. Retorna 200 se a aplicação e o banco estiverem disponíveis; banco indisponível retorna 503. |
| `GET /openapi/v1.json` | Documento OpenAPI gerado a partir dos controllers, disponível apenas em Development. Não há dependência adicional de Swagger UI. |

Resposta saudável:

```json
{"status":"healthy","application":"available","database":"available"}
```

Falhas de banco retornam `application/problem+json` com status 503. Erros HTTP e exceções usam ProblemDetails com `status`, `title`, `detail`, `type` e `traceId`. Não retornam mensagens internas, stack traces, conexão ou credenciais. A consulta ao PostgreSQL tem timeout de conexão e comando de cinco segundos. HTTP é permitido no desenvolvimento; fora dele há redirecionamento para HTTPS e HSTS.

Exemplos com a API em execução:

```powershell
Invoke-RestMethod https://localhost:7246/health
Invoke-RestMethod http://localhost:5246/health
Invoke-RestMethod https://localhost:7246/openapi/v1.json
```

### Testes e validações

```powershell
docker compose up -d --wait
dotnet restore Primora.slnx
dotnet build Primora.slnx --no-restore
dotnet test Primora.slnx --no-build --no-restore
```

A base da Etapa 1 possui 3 casos unitários e 9 de integração, preservados na Etapa 2. Cobrem disponibilidade/cancelamento, inicialização e validação de configuração, respostas 200/503, ProblemDetails para 400/404/500, ausência de dados internos nas respostas e OpenAPI em Development/Production. Um teste marcado `Category=PostgreSQL` utiliza o banco real existente via configuração Development, sem criar ou remover tabelas. Os outros utilizam uma substituição da interface do banco no host de testes, sem parar o contêiner.

Para executar somente os testes que dispensam PostgreSQL:

```powershell
dotnet test Primora.slnx --filter 'Category!=PostgreSQL'
```

Os endpoints `__tests` existem apenas no host de testes, pois seus controllers pertencem ao projeto de integração, não à API.

A validação da etapa 1 inclui restore, build sem avisos, todos os testes, HTTP e HTTPS reais com o certificado confiável, leitura do OpenAPI e conferência de que o banco continua sem tabelas de negócio. O frontend React não foi alterado. Nenhum repositório remoto, commit ou push foi criado.

### Próxima etapa do backend

A modelagem e a migration inicial foram concluídas na Etapa 2; a importação idempotente foi concluída na Etapa 3. As próximas entregas serão os endpoints de negócio e a integração com o React. Agregados e cadastros detalhados devem permanecer separados: não criar clientes fictícios para completar a carteira informada no JSON. O isolamento e a autorização por unidade serão implementados nas etapas correspondentes; a estrutura atual não representa autenticação já pronta.


## Etapa 2 — Modelagem PostgreSQL e migration inicial

O banco foi inspecionado antes da aplicação e não continha tabelas, views ou sequências de usuário. O SQL da migration foi revisado: apenas criação de estruturas, índices e registro de controle do EF, sem remoção ou alteração de estruturas existentes. Uma cópia do esquema anterior e o SQL revisado estão em `.checks/antes-modelo-inicial.sql` e `.checks/ModeloInicial.sql`, fora dos arquivos versionáveis.

Migration aplicada: `20261108012712_ModeloInicial`, em `src/Primora.Infrastructure/Persistence/Migrations/`, acompanhada do Designer e do snapshot do modelo. O comando de verificação confirmou que não há mudanças de modelo pendentes.

### Entidades e tabelas

| Entidade de domínio | Tabela | Chave primária |
| --- | --- | --- |
| VersaoDataset | versoes_dataset | id (UUID) |
| Unidade | unidades | versao_id + id textual |
| IndicadoresUnidade | indicadores_unidade | versao_id + unidade_id |
| SerieEngajamentoUnidade | serie_engajamento_unidade | versao_id + unidade_id + posicao |
| SerieFunilUnidade | serie_funil_unidade | versao_id + unidade_id + posicao |
| FatorRiscoUnidade | fatores_risco_unidade | versao_id + unidade_id + ordem_origem |
| Cliente | clientes | versao_id + unidade_id + id textual |
| HistoricoSaudeCliente | historico_saude_cliente | versao_id + unidade_id + cliente_id + data |
| EventoCliente | eventos_cliente | versao_id + unidade_id + cliente_id + ordem_origem |

Existe também `__EFMigrationsHistory`, criada pelo EF Core para controlar migrations: são nove tabelas de domínio e uma tabela técnica. Ao concluir a Etapa 2, as tabelas estavam vazias. A carga posterior da Etapa 3 está documentada abaixo.

### Integridade e representação dos dados

- As oito FKs usam exclusão `RESTRICT`. Eventos e históricos referenciam a chave completa do cliente: versão, unidade e ID. Um registro de outra unidade ou de outra versão não pode ser associado por engano.
- Os IDs de unidade e cliente permanecem `text`, sem conversão para números ou UUIDs. O mesmo ID textual pode existir em unidades/versões diferentes com identidades compostas distintas.
- A ordem de unidades e clientes é única dentro da versão. A ordem de fatores é local à unidade; a de eventos, ao cliente. Todas são posições iniciadas em 1. Eventos não são deduplicados por horário ou tipo, pois o JSON não fornece um ID de evento.
- Carteira, engajamento, usuários ativos e contagens do funil são inteiros não negativos. A soma da distribuição de saúde deve corresponder à carteira, e o risco absoluto informado deve corresponder a risco + crítico. Essas condições foram conferidas no JSON oficial antes da modelagem. Não se somam etapas do funil como categorias exclusivas.
- A carteira agregada do JSON representa 677 clientes, mas só há três cadastros detalhados. O modelo não exige que a quantidade de linhas em clientes corresponda à carteira: indicadores agregados são preservados separadamente.
- Valores monetários usam `decimal`/`numeric(18,2)`. A série proporcional do funil usa `decimal`/`numeric` sem escala fixa, preservando a precisão recebida e valores entre 0 e 1. Fórmulas do Comparativo não foram modificadas nem adicionadas nesta etapa.
- Séries de unidade guardam posições de 1 a 30, únicas por unidade e versão. Não foram atribuídas datas a essas posições.
- Scores usam datas (`DateOnly`/`date`) e valores de 0 a 100, únicos por cliente/data.
- Eventos usam `DateTimeKind.Unspecified` e `timestamp without time zone`. Nenhum fuso foi deduzido e nenhum `Z` foi acrescentado. O instante de importação da versão é metadado separado em UTC (`DateTimeOffset`/`timestamptz`).
- Fatores de risco permanecem descrições textuais da origem, sem pesos, scores ou causas estruturadas inventadas.
- O hash SHA-256 da versão é obrigatório, hexadecimal, normalizado em minúsculas e único. A futura importação utilizará esse controle para idempotência.
- Configurações explícitas ficam em `Persistence/Configurations/`; o DbContext as carrega pelo assembly. Não há propriedades sombra, seeds ou migração automática no início da API.

As chaves compostas protegem a integridade referencial por unidade; autenticação, autorização e filtros de acesso multi-tenant serão implementados nas etapas correspondentes.

### Comandos EF Core

Na raiz do backend, utilizando a configuração local já preparada:

```powershell
. .\scripts\Set-PrimoraEnvironment.ps1
dotnet ef migrations list --project src/Primora.Infrastructure --startup-project src/Primora.Api
dotnet ef migrations has-pending-model-changes --project src/Primora.Infrastructure --startup-project src/Primora.Api
```

Para aplicar migrations pendentes em um ambiente previamente inspecionado:

```powershell
dotnet ef database update --project src/Primora.Infrastructure --startup-project src/Primora.Api
```

No ambiente local atual a migration inicial já está aplicada. Não é necessário recriar banco, volume ou contêiner. O método `Down` gerado é apenas o caminho de reversão do EF e não foi executado.

### Testes da Etapa 2

```powershell
dotnet build Primora.slnx --no-restore
dotnet test Primora.slnx --no-build --no-restore
```

Total aprovado: 46 casos (11 unitários e 35 de integração), incluindo os 12 anteriores. As novas verificações cobrem as nove entidades, tipos e FKs do modelo; posições e scores inválidos; consistência dos agregados; IDs textuais; precisão decimal; associação incorreta de unidade/versão; unicidade de hash/posição; exclusões restritas; descrições vazias e leitura dos horários sem conversão de fuso.

`PostgresIntegrityTests` usa o banco real existente com dados exclusivamente sintéticos, em uma transação por teste. Todas as transações são revertidas ao finalizar, inclusive nos cenários de violação de restrição. Não executa importação, recriação de banco, truncamento ou migration reversa. A migration deve estar aplicada antes de executar essa classe. Os testes marcados `Category=PostgreSQL` podem ser excluídos com o filtro já documentado.

O `/health` permanece com o contrato da Etapa 1. Frontend, Docker, credenciais e User Secrets foram preservados. Não foram criados endpoints de negócio, commit ou push.


## Etapa 3 — Importação oficial do JSON

O executável `Primora.Importador` lê o arquivo original do frontend sem modificá-lo. A camada Application valida e prepara todas as entidades em memória; a Infrastructure grava pelo EF Core em uma transação PostgreSQL. Não há endpoints de importação, alteração de schema ou migration automática.

### Executar novamente

Abra o PowerShell na raiz do backend:

```powershell
cd "C:\Users\Guilherme\Projetos\primora-backend"
docker compose start
. .\scripts\Set-PrimoraEnvironment.ps1
dotnet run --project src/Primora.Importador -- "C:\Users\Guilherme\Projetos\desafio-primora-painel-inteligencia\src\data\dataset_painel_multitenant.json"
```

Se o Docker Desktop estiver fechado, inicie-o antes do comando. O script de ambiente existente carrega a conexão protegida no terminal. Não é necessário copiar credenciais para o projeto do importador.

O importador exige um caminho explícito para o arquivo. `--help` mostra o uso. Retorna código 0 para uma importação bem-sucedida ou conteúdo já importado, 2 para uso/dataset inválido, 1 para falha operacional e 130 para cancelamento.

### Idempotência e transação

- O SHA-256 é calculado sobre os bytes originais do arquivo, incluindo um possível BOM. Renomear/copiar o mesmo arquivo não cria versão nova. Alterações de bytes, inclusive formatação, têm outro hash e, quando válidas, geram outra versão.
- O nome de origem e o instante da primeira importação permanecem preservados ao repetir o mesmo hash. `geradoEm` é a data de referência; conteúdos válidos diferentes podem ter a mesma data e versões distintas.
- A consulta do hash e a gravação são protegidas por um lock transacional PostgreSQL derivado do hash. O índice único existente em `hash_sha256` permanece como restrição adicional.
- Todos os campos e registros são validados antes de qualquer escrita. A versão e os dependentes são gravados em duas chamadas de SaveChanges dentro da mesma transação, confirmada somente após concluir todas as inserções.
- Se houver uma falha, a operação reverte suas gravações. Em uma transação externa, utiliza savepoint e preserva o trabalho anterior do chamador. O importador exige um DbContext sem alterações pendentes e remove do rastreamento suas entidades após rollback.
- Não atualiza, apaga ou limpa versões já importadas. A CLI não imprime configuração, SQL ou credenciais.

### Validação e preservação dos dados

Campos obrigatórios, tipos, arrays, propriedades desconhecidas/duplicadas, IDs duplicados e referências de unidade são verificados. O `tenantNome` do cliente deve corresponder ao nome da unidade. Para compatibilidade com o dataset e os Selects atuais, IDs de clientes são únicos dentro do arquivo, embora o modelo físico suporte IDs iguais em escopos diferentes.

São mantidas as regras de integridade do domínio, sem calcular a carteira contando cadastros detalhados e sem somar etapas do funil como categorias exclusivas. Valores monetários que exigiriam arredondamento ou excederiam numeric(18,2) são rejeitados; decimais não representáveis com exatidão também são rejeitados.

As séries de unidade mantêm 30 posições, de 1 a 30, sem datas inventadas. Scores devem ter datas únicas em ordem crescente, representáveis pelo histórico atual. Eventos mantêm a ordem original com `ordem_origem`, inclusive quando ocorrem no mesmo horário. Seus horários devem estar sem fuso e caber na precisão de microssegundos do PostgreSQL; valores incompatíveis são rejeitados, sem conversão silenciosa. Não são criados scores, eventos, clientes, fatores de risco ou métricas adicionais.

### Carga oficial verificada

Versão importada: `b534eb00-6b66-4f06-98e4-70fba8b80926`.

SHA-256: `57d1bccadc5e2a708f29c5aa67219a5702d40271d4219a8131add469fb112d2e`.

| Tabela | Registros |
| --- | ---: |
| versoes_dataset | 1 |
| unidades | 4 |
| indicadores_unidade | 4 |
| clientes | 3 |
| historico_saude_cliente | 16 |
| eventos_cliente | 30 |
| serie_engajamento_unidade | 120 |
| serie_funil_unidade | 120 |
| fatores_risco_unidade | 7 |

Os indicadores representam uma carteira agregada de 677 clientes; os três cadastros detalhados permanecem apenas três. A segunda execução retornou `novaVersao: false`, com o mesmo ID e as contagens inalteradas. As contagens exibidas pela CLI descrevem a versão, não a quantidade de novas linhas inseridas em uma repetição.

Uma consulta independente reconstruiu o JSON a partir das nove tabelas, respeitando posições e ordens de origem, e comparou todos os campos e valores ao arquivo original com precisão decimal. Nenhuma divergência foi encontrada. O hash do arquivo original foi preservado.

### Testes da Etapa 3

```powershell
dotnet restore Primora.slnx
dotnet build Primora.slnx --no-restore
. .\scripts\Set-PrimoraEnvironment.ps1
dotnet test Primora.slnx --no-build --no-restore
```

A suíte contém 90 casos: 43 unitários e 47 de integração, preservando os 46 testes anteriores. Os novos testes cobrem validação completa, conteúdo inválido, IDs duplicados, tenant inexistente, campos incompatíveis, hashes/BOM, primeira importação, reimportação, novo conteúdo, relacionamentos e leitura exata dos valores. Simulam falha após gravar a versão tanto em transação própria quanto em savepoint, confirmando rollback integral.

Os testes PostgreSQL de importação utilizam fixtures sintéticas e revertem suas transações. Não limpam o banco e podem ser executados com o dataset oficial já importado. Os arquivos de conferência em `.checks/` são diagnósticos locais, ignorados pelo Git, e não são dependências do importador.

Arquivos principais: `Application/Importacao/` (contratos e leitor), `Infrastructure/Importacao/EfDatasetImportador.cs` (persistência), `Importador/Program.cs` (CLI), `tests/Fixtures/DatasetFixture.cs` e os testes `DatasetReaderTests`/`DatasetImportacaoTests`.

A migration `20261108012712_ModeloInicial`, o Docker, as credenciais e o frontend foram preservados. Nenhum endpoint de negócio, commit ou push foi criado nesta etapa.


## Etapa 4 — Versionamento e colaboração acadêmica

O backend é um repositório independente do frontend. O commit inicial local tem a mensagem `Estrutura inicial do backend Primora`. A branch `develop` parte da mesma versão da `main` e será a base dos próximos trabalhos.

### Publicação preparada, aguardando aprovação

- Conta proprietária: `guilhermelima2705`.
- Nome: `primora-backend`.
- Visibilidade: **Private**.
- Descrição proposta: API REST do painel Primora com ASP.NET Core 10, EF Core e PostgreSQL.
- Branch inicial proposta: `main`, com `develop` também publicada para desenvolvimento.
- Criar o repositório remoto vazio, pois README, gitignore, solução e migrations já fazem parte do histórico local.

A criação no GitHub, a associação do remoto e o primeiro push dependem de aprovação. Os comandos abaixo são apenas o plano para depois da criação autorizada:

```powershell
git remote add origin https://github.com/guilhermelima2705/primora-backend.git
git push --set-upstream origin main
git push --set-upstream origin develop
```

Depois de publicar, o proprietário poderá convidar os integrantes pelas contas GitHub ou e-mails em Settings > Collaborators. Cada convite deve ser autorizado e o integrante precisa aceitá-lo. Documentação: [convites de colaboradores no GitHub](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/repository-access-and-collaboration/inviting-collaborators-to-a-personal-repository).

Fluxo combinado para o projeto: criar branches `feature/...` a partir de `develop`, revisar por Pull Request para `develop` e promover versões estáveis para `main` por outra PR.

### Arquivos versionados e ambiente individual

O repositório inclui solução, projetos, código-fonte, configurações sem segredos, migration e snapshot, testes, fixture sintética, Docker Compose e scripts que leem segredos locais. O identificador `UserSecretsId` presente no projeto é metadado de configuração, não contém as credenciais.

`.gitignore` exclui `.secrets/`, `.env` e variantes, arquivos de User Secrets/credenciais, chaves e certificados privados, binários, `bin/`, `obj/`, caches, preferências locais de IDE, resultados de testes e `.checks/`. Os arquivos locais permanecem no computador; não são enviados ao Git. `.gitattributes` mantém os scripts `.sh` com LF para execução no contêiner Linux.

Cada integrante deve configurar seu próprio PostgreSQL local e suas próprias senhas. Não copiar as credenciais ou o banco de outro integrante. Em um clone novo, antes da primeira inicialização do seu volume local, crie os dois arquivos secretos exigidos pelo Compose:

```powershell
# Executar somente no ambiente novo do integrante, antes de inicializar o banco.
$secretFolder = Join-Path (Get-Location) '.secrets'
if (Test-Path -LiteralPath $secretFolder) { throw 'A pasta já existe: verificar a configuração local antes de continuar.' }
New-Item -ItemType Directory -Path $secretFolder | Out-Null
foreach ($secretName in @('postgres_admin_password', 'primora_app_password')) {
    $secretValue = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
    [IO.File]::WriteAllText((Join-Path $secretFolder $secretName), $secretValue)
}
```

Restrinja o acesso dessa pasta ao usuário local. Depois siga os comandos já documentados para iniciar seu banco, configurar os User Secrets, restaurar a solução e aplicar a migration. Os scripts de inicialização do PostgreSQL só rodam em um volume novo: para um volume já existente, preserve as senhas atuais. Esta etapa de Git não alterou o banco nem gerou novas credenciais.

O dataset oficial continua no frontend separado; cada integrante deve obter o arquivo fornecido para a atividade e informar seu caminho ao importador. Os dados já importados no computador do autor não são distribuídos pelo Git.


## Sprint 6 — Endpoints do painel

- `GET /unidades` retorna o array de unidades com indicadores agregados, distribuições, séries e fatores de risco.
- `GET /clientes` retorna o array de clientes detalhados com histórico de saúde e eventos.
- Ambos consultam o PostgreSQL em modo de leitura e servem apenas a versão cujo SHA-256 está em `DatasetPublicacao:HashSha256`. O padrão é o hash do dataset acadêmico importado na Etapa 3. Em outro ambiente, use `DatasetPublicacao__HashSha256` para publicar outra versão já importada. Se o hash não existir no banco, ambas as rotas retornam `[]`.
- Quando a versão existe, `X-Dataset-Gerado-Em` informa a data original `YYYY-MM-DD`. Datas e horários de eventos são enviados sem deslocamento de fuso. Eventos sem valor omitem a propriedade `valor`; zero é preservado.
- Em Development, o CORS permite `http://localhost:5173` e `http://127.0.0.1:5173`. Em produção, configure `Cors__AllowedOrigins__0` com a origem HTTPS exata do frontend, sem barra final. Adicione outras origens autorizadas por índice, quando necessário. A política expõe `X-Dataset-Gerado-Em` e permite GET sem credenciais CORS.

Com o Docker Desktop ativo, inicie o contêiner já configurado e execute na raiz do repositório:

```powershell
docker compose start
. .\scripts\Set-PrimoraEnvironment.ps1
dotnet run --project src/Primora.Api --launch-profile https
```

Em outro PowerShell 7.5 ou posterior, na raiz do repositório:

```powershell
Invoke-RestMethod https://localhost:7246/health
.\scripts\Test-PrimoraDatasetApi.ps1 -DatasetPath '..\desafio-primora-painel-inteligencia\src\data\dataset_painel_multitenant.json'
```

O script compara as duas respostas com o JSON acadêmico, incluindo ordem dos arrays, campos aninhados, datas e valores numéricos. Para os testes automatizados da solução, carregue o ambiente com `Set-PrimoraEnvironment.ps1` e execute `dotnet test Primora.slnx`.


## Contêiner local da API

O `Dockerfile` compila a API com o SDK do `global.json` e executa a publicação como usuário sem privilégios. O contêiner usa HTTP em `0.0.0.0` na porta `PORT` (padrão `10000`). Em hospedagem com TLS terminado pelo proxy, configure `Hosting__TlsTerminatedByProxy=true` para deixar o redirecionamento público a cargo do proxy. Os perfis HTTP e HTTPS locais continuam disponíveis pelo `dotnet run`.

Para simular o Render usando o PostgreSQL local já configurado, com o Docker Desktop ativo:

```powershell
docker compose start
docker build -t primora-api:render-local .
. .\scripts\Set-PrimoraEnvironment.ps1
$env:ConnectionStrings__Primora = $env:ConnectionStrings__Primora.Replace(
    'Host=127.0.0.1;Port=5433;', 'Host=primora-postgres;Port=5432;')

docker run --rm --name primora-api-render-local --memory 512m `
    --network primora-backend_default -p 127.0.0.1:10000:10000 `
    -e PORT=10000 -e ASPNETCORE_ENVIRONMENT=Production `
    -e Hosting__TlsTerminatedByProxy=true `
    -e Cors__AllowedOrigins__0=http://localhost:5173 `
    -e ConnectionStrings__Primora primora-api:render-local
```

A conexão é passada pelo ambiente do terminal, sem incluir seu valor no comando ou na imagem. Feche esse terminal após o teste para descartar a configuração voltada ao contêiner.

Em outro PowerShell 7.5 ou posterior, a partir da raiz do backend:

```powershell
Invoke-RestMethod 'http://127.0.0.1:10000/health'
.\scripts\Test-PrimoraDatasetApi.ps1 -ApiBaseUrl 'http://127.0.0.1:10000' `
    -DatasetPath '..\desafio-primora-painel-inteligencia\src\data\dataset_painel_multitenant.json'
docker stats --no-stream primora-api-render-local
```

Encerre a API com Ctrl+C. O PostgreSQL local e seu volume continuam disponíveis. Para uso no futuro Render, configure os segredos no painel do serviço e forneça a origem HTTPS do frontend em `Cors__AllowedOrigins__0`.


## Gestão de Clientes — Etapa 1

A tabela administrativa `cadastros_clientes` mantém GUID, nome obrigatório (até 200 caracteres), unidade válida, e-mail e telefone opcionais, status ativo, datas UTC e token de concorrência. O vínculo histórico opcional conserva versão, unidade e ID do cliente acadêmico, mesmo quando a unidade atual do cadastro muda. A restrição única desse vínculo impede duplicação da carga inicial. As chaves estrangeiras usam exclusão restrita.

Esta funcionalidade extra é preparada para demonstração local em `primora_gestao_demo`, PostgreSQL em loopback na porta 5433. As consultas públicas e os indicadores continuam usando o dataset publicado. A Etapa 1 contém o modelo e a carga inicial administrativa. A API e a autorização local estão descritas na Etapa 2; a interface será implementada na Etapa 3.

### Ambiente isolado

Com o PostgreSQL existente acessível, crie uma única vez o banco local `primora_gestao_demo`, pertencente ao papel local `primora_app`, após conferir o contêiner e o mapeamento loopback 127.0.0.1:5433. Preserve o banco `primora` existente. O script abaixo seleciona exclusivamente a conexão da demonstração e reutiliza a senha protegida local, sem modificar os User Secrets da API.

```powershell
. .\scripts\Set-PrimoraGestaoDemoEnvironment.ps1
dotnet build Primora.slnx -c Release
dotnet ef database update --project src/Primora.Infrastructure --startup-project src/Primora.Api --configuration Release --no-build
dotnet run --project src/Primora.Importador -c Release --no-build -- --gestao-demo "..\desafio-primora-painel-inteligencia\src\data\dataset_painel_multitenant.json"
dotnet test Primora.slnx -c Release --no-build --no-restore
```

A factory usada pelo EF CLI exige explicitamente `ConnectionStrings__Primora` apontando para `primora_gestao_demo` no loopback local e porta 5433. Ela bloqueia também o uso acidental dos User Secrets de outro banco. Os testes PostgreSQL aplicam a mesma validação antes de conectar. A gravação de entidades administrativas pelo DbContext verifica o destino e rejeita exclusão física. Esses bloqueios precisarão de revisão explícita antes de uma futura implantação da gestão em outro ambiente.

O modo `--gestao-demo` reutiliza o importador acadêmico e executa a carga administrativa na versão cujo hash corresponde ao arquivo. Repetir o comando preserva cadastros editados ou desativados e insere apenas vínculos históricos ainda ausentes. E-mail e telefone ficam vazios na carga acadêmica. A migration `20261108012712_ModeloInicial` permanece original, e a migration adicional cria somente `cadastros_clientes`, suas restrições e índices.

O token `VersaoEdicao` muda em edições e desativação. A camada de aplicação compara o token apresentado pelo chamador com a versão carregada, além do controle de concorrência do EF no SaveChanges. Clientes novos terão histórico ausente até existir uma fonte real desses dados.

## Gestão de Clientes — Etapa 2: API administrativa local

> Atualização: o acesso normal do navegador agora usa o login da Etapa 4, descrito ao final deste README. O fluxo manual de JWT abaixo é histórico e de diagnóstico.

Esta evolução adicional não pertence à Sprint 7. As operações administrativas usam somente `primora_gestao_demo`, em loopback na porta 5433, sem modificar os clientes históricos, eventos ou indicadores. Não há migration nova nesta etapa. Os três cadastros iniciais continuam vinculados ao dataset publicado por `DatasetPublicacao:HashSha256`.

### Habilitar a demonstração

Na raiz do backend, em PowerShell 7, com o PostgreSQL local já iniciado:

```powershell
. .\scripts\Set-PrimoraGestaoDemoEnvironment.ps1
. .\scripts\Set-PrimoraGestaoAccess.ps1
dotnet run --project src/Primora.Api -c Release --launch-profile https
```

Use `https://localhost:7246`. Os endpoints administrativos recusam HTTP sem TLS e conexões de clientes fora do loopback. São habilitados apenas em Development com `Gestao__Habilitada=true` e banco local validado. Por padrão retornam 404; em Production continuam 404 mesmo com a flag ligada. Não configure essas variáveis no Render.

O segundo script gera uma chave aleatória de 256 bits na primeira execução, criptografada com DPAPI da conta Windows em `.secrets/gestao-jwt.dpapi`, ignorada pelo Git. Reutiliza o arquivo existente sem sobrescrevê-lo. A chave e o token ficam em memória e não são exibidos. O token Bearer HS256 expira em uma hora; emissor, audiência, assinatura e validade são verificados. As claims `role=Administrador` e `unidade` determinam perfil e unidades autorizadas, sempre verificadas pelo backend. Para reduzir o escopo, passe `-Unidades vetor-sul`; `-Perfil Consulta` gera um token sem autorização administrativa para testes negativos.

Em outro terminal, repita os dois scripts para gerar um token com a mesma chave e consultar:

```powershell
$headers = @{ Authorization = "Bearer $PrimoraGestaoToken" }
Invoke-RestMethod 'https://localhost:7246/gestao/clientes?pagina=1&tamanhoPagina=20' -Headers $headers
```

O token é a variável de sessão `$PrimoraGestaoToken`. O parâmetro opcional `-CopiarToken` copia-o para a área de transferência somente quando solicitado. Nunca salve tokens ou chaves em código, logs, arquivos de requisição ou variáveis VITE. Limpe a área de transferência após uso e feche os terminais ao concluir. Para desabilitar a gestão no terminal atual, remova `Env:Gestao__Habilitada`, `Env:Gestao__SigningKey` e a variável `PrimoraGestaoToken`, reiniciando a API.

Esta é autenticação para demonstração local, com um operador que já controla a conta Windows. Não há login, cadastro de usuários, recuperação de senha ou revogação individual; a expiração limita a duração do token. Uma futura exposição pública exigirá uma decisão própria de identidade/autorização, preferencialmente um provedor OIDC e tokens emitidos por ele. CORS usa apenas as origens exatas configuradas, sem credenciais de cookies; em gestão local permite Authorization/Content-Type e os métodos necessários. CORS não substitui a autenticação.

### Contratos HTTP

Todos os endpoints abaixo exigem autenticação e perfil administrativo. Consultas restringem resultados às unidades autorizadas; filtro explícito por unidade não autorizada retorna 403. Um cadastro transferido com vínculo histórico exige permissão sobre a unidade atual e a unidade histórica. A listagem não revela registros fora desse escopo.

| Método | Caminho | Resultado |
| --- | --- | --- |
| GET | /gestao/clientes | Página de cadastros |
| GET | /gestao/clientes/{id} | Cadastro pelo GUID |
| POST | /gestao/clientes | 201 com DTO e Location |
| PUT | /gestao/clientes/{id} | 200 com DTO atualizado |
| PATCH | /gestao/clientes/{id}/status | 200 com DTO atualizado |

Filtros GET opcionais: `nome` (trecho, sem diferenciar maiúsculas), `tenantId`, `ativo=true|false`, `pagina` (padrão 1) e `tamanhoPagina` (padrão 20, máximo 100). A ordem é nome e GUID; uma página sem resultados retorna itens vazios. Resposta:

```json
{
  "itens": [],
  "total": 0,
  "pagina": 1,
  "tamanhoPagina": 20
}
```

Corpo de POST:

```json
{
  "nome": "Cliente de demonstração",
  "tenantId": "vetor-sul",
  "email": null,
  "telefone": null
}
```

Nome é obrigatório, até 200 caracteres. Unidade deve existir na versão publicada. E-mail opcional válido até 254 caracteres; telefone opcional até 30. Use null para contatos ausentes. GUID, status ativo e datas UTC são gerados pelo servidor. Campos desconhecidos são recusados, evitando envio de id, datas ou status no cadastro.

Resposta de criação/consulta/edição/status (GUIDs e datas abaixo são apenas exemplos):

```json
{
  "id": "11111111-1111-4111-8111-111111111111",
  "nome": "Cliente de demonstração",
  "tenantId": "vetor-sul",
  "tenantNome": "Nome da unidade retornado pelo banco",
  "email": null,
  "telefone": null,
  "ativo": true,
  "criadoEm": "2026-11-21T20:00:00+00:00",
  "atualizadoEm": "2026-11-21T20:00:00+00:00",
  "versaoEdicao": "22222222-2222-4222-8222-222222222222",
  "historico": null
}
```

O POST aceita um vínculo histórico opcional `historico: { "versaoId": "...", "tenantId": "...", "clienteId": "..." }`, usando a chave acadêmica completa. A versão deve ser a publicada, a unidade inicial deve corresponder ao cliente e o vínculo não pode estar ocupado. O vínculo não é alterado pelo PUT.

PUT recebe `versaoEdicao`, `nome`, `tenantId`, `email` e `telefone`; é uma substituição dos dados editáveis, portanto contatos omitidos ficam nulos. PATCH recebe exclusivamente:

```json
{
  "ativo": false,
  "versaoEdicao": "22222222-2222-4222-8222-222222222222"
}
```

Para reativar, use `ativo: true` e a versão mais recente. O cliente React deverá guardar `versaoEdicao` da resposta e reenviá-la nas mutações. Versões desatualizadas retornam 409; o EF também detecta alterações ocorridas entre a leitura e a gravação. Não há DELETE. A desativação mantém o cadastro no banco e não altera o histórico.

Erros usam ProblemDetails (`application/problem+json`) e traceId: 400 para entrada inválida, 401 para ausência/token inválido, 403 para perfil/unidade/transporte não autorizado, 404 para cadastro inexistente ou rotas desabilitadas e 409 para concorrência/vínculo duplicado. Exemplo:

```json
{
  "title": "Não foi possível concluir a operação.",
  "status": 409,
  "detail": "O cadastro foi alterado. Recarregue antes de salvar.",
  "traceId": "identificador-da-requisicao"
}
```

### Validação e próxima etapa

```powershell
. .\scripts\Set-PrimoraGestaoDemoEnvironment.ps1
dotnet build Primora.slnx -c Release
dotnet test Primora.slnx -c Release --no-build --no-restore
```

Os testes PostgreSQL validam o destino antes de abrir a conexão. As fixtures administrativas são criadas em transações com rollback, cobrindo CRUD lógico, filtros, paginação, vínculo histórico, concorrência, autenticação JWT real, perfis, unidades, HTTPS, CORS e preservação das tabelas acadêmicas. A suíte existente continua sendo executada. Nenhum teste depende do Neon.

Para a Etapa 3, o React consumirá estes DTOs em /gestao-clientes, com token apenas em memória, sem VITE de credenciais. Deve tratar 401/403, recarregar em 409, conservar o token de versão e mostrar link ao histórico somente quando o vínculo existir. A interface administrativa deverá permanecer restrita à demonstração local; a versão pública continuará consultiva.

## Gestão de Clientes — Etapa 4: login de demonstração

Este é o fluxo atual para o navegador. As instruções de geração e colagem manual de JWT das etapas anteriores ficam como histórico/diagnóstico; o uso normal agora é a tela `/login`.

O administrador é configurado exclusivamente na conta Windows local, em `.secrets/gestao-login.dpapi`, ignorada pelo Git e pelo Docker. O arquivo contém identificação, unidades permitidas e **hash PBKDF2-HMAC-SHA256**, com salt aleatório de 16 bytes, 600.000 iterações e saída de 32 bytes, dentro de proteção DPAPI. A senha original não é persistida. A chave JWT continua em `.secrets/gestao-jwt.dpapi`; o script legado ganhou `-SomenteConfiguracao` para carregar essa chave sem emitir token.

### Inicialização normal

No Windows PowerShell já disponível, a partir da raiz do backend:

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy RemoteSigned
$ErrorActionPreference = 'Stop'
. .\scripts\Set-PrimoraGestaoDemoEnvironment.ps1
. .\scripts\Set-PrimoraGestaoLogin.ps1
dotnet run --project src/Primora.Api -c Release --launch-profile https
```

A liberação de scripts vale somente para esse terminal, sem alterar política global. O PostgreSQL existente deve estar iniciado. Não use configurações do Neon: os scripts e a API validam loopback, porta 5433 e banco `primora_gestao_demo`.

Na primeira configuração, use `Set-PrimoraGestaoLogin.ps1 -CopiarSenha`: uma senha forte é gerada e copiada sem ser exibida. O usuário inicial é o valor padrão documentado no próprio parâmetro do script e aparece pré-preenchido na interface. Pode ser personalizado com `-Usuario`; nesse caso ajuste o campo de usuário na tela. A configuração existente não é substituída em inicializações normais.

Abra o frontend em `http://127.0.0.1:5173/login`. Usuário e senha são enviados via HTTPS somente a `https://localhost:7246/auth/login`. Não há mais necessidade de gerar JWT pelo terminal. O script de token antigo continua disponível para diagnóstico autorizado local.

### Definir ou redefinir a senha sem histórico em texto puro

Pare a API e execute na raiz do backend:

```powershell
. .\scripts\Set-PrimoraGestaoDemoEnvironment.ps1
$senha = Read-Host 'Nova senha (12 a 256 caracteres)' -AsSecureString
. .\scripts\Set-PrimoraGestaoLogin.ps1 -Redefinir -Senha $senha
dotnet run --project src/Primora.Api -c Release --launch-profile https
```

Use `-CopiarSenha` junto de `-Redefinir` somente se quiser copiar a nova senha. Sem `-Senha`, a redefinição gera outra senha aleatória. A senha anterior não pode ser recuperada a partir do hash. Identificação e unidades anteriores são preservadas na redefinição quando esses parâmetros não forem passados explicitamente. A substituição do arquivo é atômica e guarda um backup DPAPI do hash anterior em `.secrets`; esses backups não contêm a senha em texto puro e permanecem ignorados pelo Git. Reinicie a API para carregar o novo hash.

Se a API estiver rodando em um terminal, encerre com Ctrl+C. Para encerrar apenas a instância local iniciada em segundo plano nesta preparação, confirme o executável antes:

```powershell
$executavelDemo = Join-Path (Get-Location) 'src\Primora.Api\bin\Release\net10.0\Primora.Api.exe'
$processosDemo = Get-NetTCPConnection -LocalPort 7246 -State Listen -ErrorAction SilentlyContinue |
    Select-Object -ExpandProperty OwningProcess -Unique
foreach ($idDemo in $processosDemo) {
    $processoDemo = Get-Process -Id $idDemo -ErrorAction SilentlyContinue
    if ($processoDemo.Path -eq $executavelDemo) { Stop-Process -Id $idDemo }
}
```

### Contrato e proteções

`POST /auth/login` recebe `usuario` e `senha`. Retorna `accessToken`, `tokenType`, `expiraEm` (UTC) e `usuario` com `nome`, `perfil` e `unidades`. O JWT dura uma hora e reutiliza emissor, audiência, assinatura HS256, claims de perfil e unidades e validação já existentes. Não há senha/chave no React nem em variáveis VITE.

- Credenciais incorretas: 401 com mensagem genérica, sem indicar qual campo falhou.
- Campos inválidos: 400.
- Limite: cinco requisições de login por minuto por endereço local, sem fila, incluindo tentativas válidas e inválidas. Excesso: 429 e Retry-After.
- Somente HTTPS, cliente de loopback, ambiente Development e habilitação explícita.
- Na demonstração, consultas acadêmicas também exigem token e retornam apenas as unidades permitidas e seus clientes. As operações administrativas continuam exigindo perfil Administrador.
- `/health` permanece público para disponibilidade. A autenticação inicial é anônima; os demais recursos da demonstração ficam protegidos.
- Em Production, `/auth/*` e `/gestao/*` continuam 404, mesmo com flag habilitada. `/unidades` e `/clientes` mantêm os arrays públicos do painel.
- CORS continua com origens exatas; não há credenciais de cookies, curinga ou redirecionamento autorizado de requisições com tokens.
- Respostas de login usam no-store; senhas e tokens não são enviados a logs da aplicação.

O frontend guarda sessão exclusivamente em memória, mostra a identificação e Sair no cabeçalho e retorna ao login após logout, vencimento ou HTTP 401. As quatro rotas são protegidas localmente, inclusive acesso direto. Recarregar exige novo login.

### Testes e limitações

Execute os testes no ambiente local isolado:

```powershell
. .\scripts\Set-PrimoraGestaoDemoEnvironment.ps1
dotnet build Primora.slnx -c Release
dotnet test Primora.slnx -c Release
```

Há testes de hash/salt, credenciais, obrigatoriedade, JWT e validade, bloqueio sem token, limitação, escopo por unidade, HTTPS/loopback, produção pública e manutenção dos testes de CRUD/concorrência. Testes em ambiente Production usam o PostgreSQL local de demonstração, nunca o Neon. Nenhuma migration nova foi necessária.

Trata-se de um único operador local, sem cadastro, recuperação de senha, refresh token ou revogação individual. Alterar a senha não revoga JWTs já emitidos: eles expiram em uma hora. O limitador é por processo e reinicia com a API. Publicação de autenticação administrativa exigirá revisão própria; nada foi habilitado no Render, Neon ou Vercel.

Arquivos criados especificamente na Etapa 4:
- src/Primora.Application/Autenticacao/SenhaDemonstracao.cs
- src/Primora.Api/Gestao/LoginDemonstracao.cs
- src/Primora.Api/Controllers/AuthController.cs
- scripts/Set-PrimoraGestaoLogin.ps1
- tests/Primora.UnitTests/SenhaDemonstracaoTests.cs
- tests/Primora.IntegrationTests/LoginTests.cs

Arquivos anteriores ajustados nesta etapa: src/Primora.Api/Gestao/AcessoGestao.cs, src/Primora.Api/Program.cs, src/Primora.Api/Controllers/DatasetController.cs, scripts/Set-PrimoraGestaoAccess.ps1, tests/Primora.IntegrationTests/PrimoraApiFactory.cs e README.md. As demais alterações pendentes das etapas anteriores foram preservadas.
## Ambiente de apresentação — iniciar e encerrar

Na área de trabalho foram preparados os atalhos **Primora — Demonstração** e **Primora — Encerrar**.

- **Demonstração** verifica o banco, carrega a configuração existente, inicia ou reaproveita API/frontend e abre a tela de login.
- **Encerrar** para somente os processos que o inicializador criou e registrou. Serviços que já estavam abertos e foram reaproveitados são preservados.
- Fechar o navegador não encerra os servidores.

Também é possível iniciar com um único comando, sem depender de PowerShell 7 e sem alterar a política global do Windows:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "C:\Users\Guilherme\Projetos\primora-backend\scripts\Start-PrimoraDemonstracao.ps1"
```

Para encerrar:

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "C:\Users\Guilherme\Projetos\primora-backend\scripts\Stop-PrimoraDemonstracao.ps1"
```

O banco fica ligado por padrão, pois o contêiner PostgreSQL também pode ser usado por outras atividades locais. Se quiser parar o banco que foi iniciado pelo inicializador, acrescente `-PararBanco` ao comando de encerramento. O script só aceita esse encerramento quando o ID do contêiner e o instante de inicialização correspondem ao registro criado por ele. O volume e os dados não são removidos. O Docker Desktop nunca é encerrado automaticamente, para não afetar outros contêineres.

### Comportamento e proteções

Os scripts reutilizam Set-PrimoraGestaoDemoEnvironment.ps1, Set-PrimoraGestaoLogin.ps1 e o mecanismo JWT local existente. **Não criam nem redefinem senha**. As configurações DPAPI de login e JWT devem existir antes de iniciar. Use o usuário e a senha já configurados.

O contêiner existente precisa pertencer ao compose deste repositório e publicar somente 127.0.0.1:5433. O destino é conferido por consulta somente de leitura a primora_gestao_demo e verificação do schema existente. O contexto Docker deve usar o canal local do Windows; destinos Docker remotos são recusados antes de qualquer conexão ao engine. As operações seguintes ficam fixadas nesse canal local.

A API usa HTTPS em localhost:7246, configuração Development e autenticação de demonstração. A compilação Release usa --no-restore; dependências e ferramentas precisam estar previamente instaladas. O frontend usa o Vite já instalado em node_modules, em 127.0.0.1:5173 com --strictPort e VITE_API_BASE_URL=https://localhost:7246. Credenciais do backend são retiradas do ambiente do processo do frontend.

A verificação da API usa /health, confirma bloqueio anônimo das consultas e confere o acesso administrativo com o mecanismo local, sem expor nem copiar tokens. A configuração efetiva do frontend também é conferida. Requisições HTTPS validam o certificado normalmente e não seguem redirecionamentos. Nenhum certificado é instalado ou validação TLS é desativada.

Se API ou frontend já estiverem ativos, o inicializador confere o executável, o projeto e a disponibilidade antes de reaproveitar. Uma porta ocupada por outro projeto causa erro claro, sem encerrá-lo. Chamadas simultâneas são bloqueadas por mutex.

O registro de controle fica em .checks/demonstracao-state.json, ignorado pelo Git, contendo apenas identificação dos processos e do contêiner. O encerramento confere PID, instante de criação, executável e, no caso do frontend, o caminho do Vite. Isso evita encerrar um processo diferente que reutilizou um PID antigo. Os logs locais também ficam em .checks, sem senhas, tokens ou strings de conexão.

Em falha de inicialização, apenas os processos novos daquela tentativa são encerrados; instâncias anteriores e o banco são preservados. O atalho de início mantém a mensagem de erro visível quando há uma falha. O parâmetro opcional -SemNavegador permite testes automatizados sem abrir novas abas.

### Validação desta preparação

- Partida a frio com PostgreSQL, API e frontend parados: aprovada, aproximadamente 19 segundos, com Docker Desktop já disponível.
- Nova chamada com serviços ativos: aprovada, aproximadamente 5 segundos, mantendo os mesmos processos.
- Serviços que já existiam antes do inicializador: reaproveitados e preservados pelo encerramento.
- Inicialização simultânea: bloqueada sem criar servidores adicionais.
- Processo Node que não pertence ao Vite do projeto: preservado.
- Destino Docker remoto de teste: recusado antes de conectar.
- Encerramento de API/frontend registrados e do contêiner iniciado pelo script: aprovado; volume preservado.
- CRUD real após iniciar: aprovado. O cadastro criado pelo teste fica identificado e inativo.
- Arrays completos de /unidades e /clientes e data X-Dataset-Gerado-Em: equivalentes ao JSON oficial.
- Arquivos de credenciais, migration inicial e todos os cadastros que já existiam antes dos testes: preservados por comparação de fingerprints.
- Abertura automática do login no navegador: executada.
- Nenhuma migration, importação, instalação, publicação, commit ou PR foi executada.

O ramo que abre o Docker Desktop quando o engine está desligado foi implementado; a validação a frio manteve o engine aberto para preservar outros contêineres ativos do usuário. Se o contêiner estiver ausente, o certificado não for confiável ou faltar uma ferramenta, o script informa o problema e não tenta instalar, recriar o banco ou alterar segurança.

Arquivos criados: scripts/Start-PrimoraDemonstracao.ps1, scripts/Stop-PrimoraDemonstracao.ps1 e scripts/PrimoraDemonstracao.Common.ps1. Arquivo atualizado: README.md. As demais alterações pendentes das etapas anteriores foram preservadas.

## Demonstração isolada na nuvem

A branch feature/gestao-clientes-nuvem acrescenta usuários PostgreSQL e mantém os modos acadêmico público e demonstração local.

Habilitação da API: ASPNETCORE_ENVIRONMENT=Production, Gestao__Habilitada=true e Gestao__Nuvem__Habilitada=true. Configure Gestao__Nuvem__HostDireto com o endpoint direto exato do projeto isolado. O banco deve chamar-se primora_gestao_demo; conexões remotas exigem SSL Mode=VerifyFull. ConnectionStrings__Primora e Gestao__SigningKey são segredos do serviço Render. Não reutilize a chave JWT ou as credenciais da demonstração local. Hosting__TlsTerminatedByProxy=true permite o TLS encerrado pelo proxy gerenciado; não exponha a porta interna do contêiner fora dessa infraestrutura.

Configure Cors__AllowedOrigins__0 com a origem HTTPS exata do frontend de demonstração. GET /health permanece público; /auth/login aceita credenciais, e os demais endpoints exigem JWT. O token dura uma hora e possui emissor específico da nuvem. Logout remove a sessão do navegador; não revoga tokens já copiados.

Migrations e provisionamento são comandos administrativos executados fora da API, com conexão direta e destino explicitamente validado. O importador aceita --inspecionar-demo, --provisionar-demo <json> e --permissoes-demo. O provisionamento exige Bootstrap__Usuario e Bootstrap__SenhaHash (PBKDF2-SHA256 existente), preserva administradores existentes e não redefine senhas. O comando de permissões exige Bootstrap__BancoSenha forte em memória. Não grave esses valores no Git ou no frontend.

O papel primora_demo_api tem leitura das tabelas acadêmicas e de autenticação e SELECT/INSERT/UPDATE em cadastros_clientes. Não recebe DELETE, DDL ou escrita acadêmica. Novas tabelas precisam de revisão explícita de permissões. O Render usa conexão pooler; a API não executa migrations nem seeds na inicialização.

O script Set-PrimoraNuvemEnvironment.ps1 é apenas uma conveniência do operador Windows para carregar credenciais DPAPI locais ignoradas. O contêiner usa variáveis protegidas do Render e não depende de DPAPI.

Render Free e Neon podem suspender por inatividade. Aguarde a inicialização e tente novamente; operações de cadastro não são repetidas automaticamente. Mantenha o ambiente acadêmico existente em projetos e serviços separados.