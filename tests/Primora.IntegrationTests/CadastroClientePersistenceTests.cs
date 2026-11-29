using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Primora.Application.Importacao;
using Primora.Domain.Entities;
using Primora.Infrastructure.Importacao;
using Primora.Infrastructure.Persistence;
using Primora.Tests.Fixtures;

namespace Primora.IntegrationTests;

[Trait("Category", "PostgreSQL")]
public sealed class CadastroClientePersistenceTests : IAsyncLifetime
{
    private PrimoraApiFactory factory = null!;
    private AsyncServiceScope scope;
    private PrimoraDbContext database = null!;
    private IDbContextTransaction transaction = null!;
    private Guid versao;
    private string hash = string.Empty;

    public async Task InitializeAsync()
    {
        factory = new PrimoraApiFactory(realDatabase: true);
        scope = factory.Services.CreateAsyncScope();
        database = scope.ServiceProvider.GetRequiredService<PrimoraDbContext>();
        transaction = await database.Database.BeginTransactionAsync();
        var importer = scope.ServiceProvider.GetRequiredService<IDatasetImportador>();
        var resultado = await importer.ImportarAsync(DatasetFixture.Bytes(DatasetFixture.Create()), "fixture.json");
        versao = resultado.VersaoId;
        hash = resultado.HashSha256;
        database.ChangeTracker.Clear();
    }

    public async Task DisposeAsync()
    {
        await transaction.RollbackAsync();
        await transaction.DisposeAsync();
        await scope.DisposeAsync();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task Carga_idempotente_preserva_historicos_e_cadastro_editado()
    {
        var antes = await SnapshotAcademico();
        var carga = new CargaCadastrosDemonstracao(database);
        Assert.Equal(1, await carga.ExecutarAsync(hash));
        var cadastro = await database.CadastrosClientes.SingleAsync(x => x.HistoricoVersaoId == versao);
        Assert.Equal("cliente-a", cadastro.HistoricoClienteId);
        Assert.Equal("unidade-a", cadastro.HistoricoUnidadeId);
        Assert.Null(cadastro.Email);
        Assert.Null(cadastro.Telefone);
        cadastro.AtualizarDados(versao, "unidade-b", "Nome administrativo");
        cadastro.Desativar();
        await database.SaveChangesAsync();
        Assert.Equal(0, await carga.ExecutarAsync(hash));
        database.ChangeTracker.Clear();
        cadastro = await database.CadastrosClientes.SingleAsync(x => x.HistoricoVersaoId == versao);
        Assert.False(cadastro.Ativo);
        Assert.Equal("Nome administrativo", cadastro.Nome);
        Assert.Equal("unidade-a", cadastro.HistoricoUnidadeId);
        Assert.Equal(antes, await SnapshotAcademico());
    }

    [Fact]
    public async Task Persiste_opcionais_datas_e_token_sem_historico()
    {
        var cadastro = new CadastroCliente(versao, "unidade-a", "Cadastro", "cliente@example.com", "(61) 99999-0000");
        database.Add(cadastro);
        await database.SaveChangesAsync();
        var id = cadastro.Id;
        var token = cadastro.VersaoEdicao;
        database.ChangeTracker.Clear();
        var salvo = await database.CadastrosClientes.SingleAsync(x => x.Id == id);
        Assert.Equal("cliente@example.com", salvo.Email);
        Assert.Equal("(61) 99999-0000", salvo.Telefone);
        Assert.True(salvo.Ativo);
        Assert.Null(salvo.ClienteHistorico);
        Assert.Equal(TimeSpan.Zero, salvo.CriadoEm.Offset);
        Assert.Equal(TimeSpan.Zero, salvo.AtualizadoEm.Offset);
        Assert.Equal(token, salvo.VersaoEdicao);
        salvo.Desativar();
        await database.SaveChangesAsync();
        database.ChangeTracker.Clear();
        Assert.False((await database.CadastrosClientes.SingleAsync(x => x.Id == id)).Ativo);
    }

    [Fact]
    public async Task Unidade_inexistente_e_bloqueada_pela_FK()
    {
        database.Add(new CadastroCliente(versao, "inexistente", "Nome"));
        var erro = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(erro.InnerException).SqlState);
    }

    [Fact]
    public async Task Vinculo_historico_exige_cliente_unidade_e_versao_corretos()
    {
        var errado = new Cliente(versao, "unidade-b", "cliente-a", "Cliente", 1);
        database.Add(new CadastroCliente(versao, "unidade-b", "Nome", historico: errado));
        var erro = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(erro.InnerException).SqlState);
    }

    [Fact]
    public async Task Vinculo_duplicado_e_rejeitado()
    {
        var cliente = await database.Clientes.AsNoTracking().SingleAsync(x => x.VersaoId == versao);
        database.AddRange(new CadastroCliente(versao, cliente.UnidadeId, "Um", historico: cliente),
            new CadastroCliente(versao, cliente.UnidadeId, "Dois", historico: cliente));
        var erro = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(erro.InnerException).SqlState);
    }

    [Fact]
    public async Task Edicao_concorrente_e_detectada()
    {
        var cadastro = new CadastroCliente(versao, "unidade-a", "Inicial");
        database.Add(cadastro);
        await database.SaveChangesAsync();
        var tokenAntigo = cadastro.VersaoEdicao;
        cadastro.AtualizarDados(versao, "unidade-a", "Primeira edição");
        await database.SaveChangesAsync();
        database.Entry(cadastro).Property(x => x.VersaoEdicao).OriginalValue = tokenAntigo;
        cadastro.AtualizarDados(versao, "unidade-a", "Edição atrasada");
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => database.SaveChangesAsync());
    }

    [Fact]
    public async Task Exclusao_fisica_por_EF_e_bloqueada()
    {
        var cadastro = new CadastroCliente(versao, "unidade-a", "Nome");
        database.Add(cadastro);
        await database.SaveChangesAsync();
        database.Remove(cadastro);
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync());
    }

    private async Task<string> SnapshotAcademico() =>
        await database.Database.SqlQueryRaw<string>("""
            SELECT coalesce(jsonb_agg(row_data ORDER BY row_data::text)::text,'[]') AS "Value"
            FROM (
                SELECT jsonb_build_object('tabela','clientes','dados',to_jsonb(c)) AS row_data
                FROM public.clientes c
                UNION ALL SELECT jsonb_build_object('tabela','eventos','dados',to_jsonb(e)) FROM public.eventos_cliente e
                UNION ALL SELECT jsonb_build_object('tabela','scores','dados',to_jsonb(h)) FROM public.historico_saude_cliente h
                UNION ALL SELECT jsonb_build_object('tabela','indicadores','dados',to_jsonb(i)) FROM public.indicadores_unidade i
                UNION ALL SELECT jsonb_build_object('tabela','unidades','dados',to_jsonb(u)) FROM public.unidades u
            ) snapshot
            """).SingleAsync();
}
