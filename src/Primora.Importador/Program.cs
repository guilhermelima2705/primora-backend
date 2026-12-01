using Microsoft.Extensions.Configuration;
using Primora.Application.Autenticacao;
using Primora.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Primora.Application;
using Primora.Application.Importacao;
using Primora.Infrastructure;
using Primora.Infrastructure.Importacao;
using Primora.Infrastructure.Persistence;

if (args.Length == 1 && args[0] is "--help" or "-h")
{
    Console.WriteLine("Uso: dotnet run --project src/Primora.Importador -- [--gestao-demo] <caminho-do-json>");
    return 0;
}
var provisionar = args.Length == 2 && args[0] == "--provisionar-demo";
var gestaoDemo = args.Length == 2 && args[0] == "--gestao-demo" || provisionar;
var auditar = args.Length == 1 && args[0] == "--auditar-permissoes";
var permissoes = args.Length == 1 && args[0] == "--permissoes-demo";
var inspecionar = args.Length == 1 && args[0] == "--inspecionar-demo";
var configuracao = new ConfigurationBuilder().AddEnvironmentVariables().Build();
if (args.Length != 1 && !gestaoDemo)
{
    Console.Error.WriteLine("Informe exatamente um caminho de arquivo JSON. Use --help para instruções.");
    return 2;
}
using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, signal) => { signal.Cancel = true; cancellation.Cancel(); };
try
{
    if (gestaoDemo || inspecionar || permissoes || auditar) BancoDemonstracao.Validar(Environment.GetEnvironmentVariable("ConnectionStrings__Primora"), configuracao);
    var caminho = gestaoDemo ? args[1] : args[0];
    var content = inspecionar || permissoes || auditar ? [] : await File.ReadAllBytesAsync(caminho, cancellation.Token);
    var builder = Host.CreateApplicationBuilder();
    // Saída resumida: nunca registrar configuração, SQL ou credenciais no console do importador.
    builder.Logging.ClearProviders();
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure();
    using var host = builder.Build();
    await using var scope = host.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<PrimoraDbContext>();
    if (gestaoDemo || inspecionar || permissoes || auditar) database.ValidarDestinoDemonstracao();
    if (auditar)
    {
        await database.Database.OpenConnectionAsync(cancellation.Token);
        await using var command = database.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT rolsuper OR rolcreaterole OR rolcreatedb OR rolreplication OR rolbypassrls FROM pg_roles WHERE rolname=current_user";
        await using (var flags = database.Database.GetDbConnection().CreateCommand())
        {
            flags.CommandText = "SELECT current_user,rolsuper,rolcreaterole,rolcreatedb,rolreplication,rolbypassrls FROM pg_roles WHERE rolname=current_user";
            await using var reader = await flags.ExecuteReaderAsync(cancellation.Token);
            await reader.ReadAsync(cancellation.Token);
            Console.WriteLine($"Papel={reader.GetString(0)} super={reader.GetBoolean(1)} role={reader.GetBoolean(2)} db={reader.GetBoolean(3)} replicacao={reader.GetBoolean(4)} bypass={reader.GetBoolean(5)}");
        }
        if ((bool)(await command.ExecuteScalarAsync(cancellation.Token))!) throw new InvalidOperationException("Privilégios administrativos inesperados.");
        var proibidos = new[] { "DELETE FROM cadastros_clientes WHERE false", "INSERT INTO usuarios DEFAULT VALUES", "UPDATE unidades SET nome=nome WHERE false", "CREATE TABLE public.primora_verificacao_bloqueio(id integer)", "ALTER TABLE cadastros_clientes ADD COLUMN primora_verificacao_bloqueio integer", "CREATE TEMP TABLE primora_verificacao_bloqueio(id integer)" };
        foreach (var sql in proibidos)
        {
            await using var tx = await database.Database.GetDbConnection().BeginTransactionAsync(cancellation.Token);
            command.Transaction = tx;
            command.CommandText = sql;
            var bloqueado = false;
            try { await command.ExecuteNonQueryAsync(cancellation.Token); }
            catch (Npgsql.PostgresException ex) when (ex.SqlState == "42501") { bloqueado = true; }
            finally { await tx.RollbackAsync(CancellationToken.None); }
            if (!bloqueado) throw new InvalidOperationException("Operação proibida foi aceita.");
            command.Transaction = null;
        }
        Console.WriteLine("Seis operações proibidas bloqueadas; sem administração; transações revertidas.");
        return 0;
    }
    if (permissoes)
    {
        if (!configuracao.GetValue<bool>("Gestao:Nuvem:Habilitada")) throw new InvalidOperationException("Somente banco nuvem isolado.");
        var senhaBanco = configuracao["Bootstrap:BancoSenha"];
        if (string.IsNullOrWhiteSpace(senhaBanco) || senhaBanco.Length < 24) throw new InvalidOperationException("Configure a senha forte do papel da API em memória.");
        await database.Database.OpenConnectionAsync(cancellation.Token);
        await using var command = database.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM pg_roles WHERE rolname='primora_demo_api')";
        if (!(bool)(await command.ExecuteScalarAsync(cancellation.Token))!)
        {
            command.CommandText = "SELECT format('CREATE ROLE primora_demo_api LOGIN PASSWORD %L NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT NOREPLICATION NOBYPASSRLS', @senha)";
            var parameter=command.CreateParameter();parameter.ParameterName="senha";parameter.Value=senhaBanco;command.Parameters.Add(parameter);
            var create=(string)(await command.ExecuteScalarAsync(cancellation.Token))!;
            command.Parameters.Clear();command.CommandText=create;
            await command.ExecuteNonQueryAsync(cancellation.Token);
        }
        if (configuracao.GetValue<bool>("Bootstrap:RedefinirBanco"))
        {
            command.CommandText = "SELECT format('ALTER ROLE primora_demo_api PASSWORD %L', @senha)";
            var parameter=command.CreateParameter();parameter.ParameterName="senha";parameter.Value=senhaBanco;command.Parameters.Add(parameter);
            var alter=(string)(await command.ExecuteScalarAsync(cancellation.Token))!;
            command.Parameters.Clear();command.CommandText=alter;
            await command.ExecuteNonQueryAsync(cancellation.Token);
        }
        command.CommandText = "REVOKE ALL ON DATABASE primora_gestao_demo FROM PUBLIC; GRANT CONNECT ON DATABASE primora_gestao_demo TO primora_demo_api; REVOKE CREATE ON SCHEMA public FROM PUBLIC; GRANT USAGE ON SCHEMA public TO primora_demo_api; GRANT SELECT ON versoes_dataset,unidades,indicadores_unidade,serie_engajamento_unidade,serie_funil_unidade,fatores_risco_unidade,clientes,historico_saude_cliente,eventos_cliente,usuarios,usuario_unidades TO primora_demo_api; GRANT SELECT,INSERT,UPDATE ON cadastros_clientes TO primora_demo_api;";
        await command.ExecuteNonQueryAsync(cancellation.Token);
        Console.WriteLine("Papel da API configurado; sem DELETE, DDL, escrita acadêmica ou administração de usuários.");
        return 0;
    }
    if (inspecionar)
    {
        await database.Database.OpenConnectionAsync(cancellation.Token);
        await using var command = database.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT current_database(), (SELECT count(*) FROM pg_tables WHERE schemaname='public')";
        await using var reader = await command.ExecuteReaderAsync(cancellation.Token);
        await reader.ReadAsync(cancellation.Token);
        Console.WriteLine($"Banco: {reader.GetString(0)}; tabelas públicas: {reader.GetInt64(1)}.");
        return 0;
    }
    if (provisionar && (!configuracao.GetValue<bool>("Gestao:Nuvem:Habilitada") ||
        !SenhaDemonstracao.FormatoValido(configuracao["Bootstrap:SenhaHash"]) ||
        string.IsNullOrWhiteSpace(configuracao["Bootstrap:Usuario"])))
        throw new InvalidOperationException("Configure o administrador de forma protegida antes do provisionamento.");
    var importer = scope.ServiceProvider.GetRequiredService<IDatasetImportador>();
    var result = await importer.ImportarAsync(content, Path.GetFileName(caminho), cancellation.Token);
    if (gestaoDemo)
    {
        var quantidade = await new CargaCadastrosDemonstracao(database).ExecutarAsync(result.HashSha256, cancellation.Token);
        Console.WriteLine($"Cadastros administrativos novos: {quantidade}.");
    }
    if (provisionar)
    {
        var nome = configuracao["Bootstrap:Usuario"]!.Trim();
        var normalizado = nome.ToUpperInvariant();
        if (!await database.Usuarios.AnyAsync(u => u.NomeNormalizado == normalizado, cancellation.Token))
        {
            var usuario = new Usuario(nome, configuracao["Bootstrap:SenhaHash"]!);
            var unidades = await database.Unidades.Where(u => u.VersaoId == result.VersaoId).ToListAsync(cancellation.Token);
            foreach (var unidade in unidades) usuario.Unidades.Add(new UsuarioUnidade(usuario.Id, unidade.VersaoId, unidade.Id));
            database.Usuarios.Add(usuario);
            await database.SaveChangesAsync(cancellation.Token);
            Console.WriteLine("Administrador criado; credenciais omitidas.");
        }
        else Console.WriteLine("Administrador existente preservado, sem redefinição de senha.");
    }
    Console.WriteLine(result.NovaVersao ? "Importação concluída." : "Conteúdo já importado. Nenhum registro foi duplicado.");
    Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
    return 0;
}
catch (DatasetInvalidoException error)
{
    Console.Error.WriteLine("Dataset rejeitado: " + error.Message);
    return 2;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Importação cancelada.");
    return 130;
}
catch (Exception error)
{
    if (auditar || permissoes) Console.Error.WriteLine("Auditoria: " + error.GetType().Name + "; " + (error is Npgsql.PostgresException pg ? pg.SqlState : error.Message));
    Console.Error.WriteLine("Não foi possível concluir a importação. Verifique o caminho, a configuração e o PostgreSQL. O hash permite repetir a operação sem duplicar dados.");
    return 1;
}
