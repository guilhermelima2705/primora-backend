using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Primora.Application.Gestao;
using Primora.Domain.Entities;
using Primora.Infrastructure.Persistence;

namespace Primora.Infrastructure.Gestao;

internal sealed class EfGestaoClientes(PrimoraDbContext database, IOptions<DatasetPublicacaoOptions> publicacao) : IGestaoClientes
{
    private static readonly Expression<Func<CadastroCliente, CadastroClienteDto>> Projecao = cadastro =>
        new(cadastro.Id, cadastro.Nome, cadastro.UnidadeId, cadastro.Unidade.Nome,
            cadastro.Email, cadastro.Telefone, cadastro.Ativo, cadastro.CriadoEm, cadastro.AtualizadoEm,
            cadastro.VersaoEdicao, cadastro.HistoricoVersaoId.HasValue
                ? new VinculoHistoricoDto(cadastro.HistoricoVersaoId.Value, cadastro.HistoricoUnidadeId!, cadastro.HistoricoClienteId!)
                : null);

    public async Task<PaginaCadastros> ListarAsync(ConsultaCadastros consulta, IReadOnlyCollection<string> unidades,
        CancellationToken cancellationToken)
    {
        Validar(consulta);
        var versao = await VersaoAsync(cancellationToken);
        var permitidas = unidades.ToArray();
        var query = database.CadastrosClientes.AsNoTracking()
            .Where(c => c.UnidadeVersaoId == versao && permitidas.Contains(c.UnidadeId) && (c.HistoricoUnidadeId == null || permitidas.Contains(c.HistoricoUnidadeId)));
        if (!string.IsNullOrWhiteSpace(consulta.TenantId))
        {
            Autorizar(consulta.TenantId, unidades);
            query = query.Where(c => c.UnidadeId == consulta.TenantId);
        }
        if (!string.IsNullOrWhiteSpace(consulta.Nome))
        {
            var nome = consulta.Nome.Trim().ToLowerInvariant();
            query = query.Where(c => c.Nome.ToLower().Contains(nome));
        }
        if (consulta.Ativo.HasValue) query = query.Where(c => c.Ativo == consulta.Ativo.Value);
        var total = await query.CountAsync(cancellationToken);
        var offset = ((long)consulta.Pagina - 1) * consulta.TamanhoPagina;
        if (offset > int.MaxValue) return new([], total, consulta.Pagina, consulta.TamanhoPagina);
        var itens = await query.OrderBy(c => c.Nome).ThenBy(c => c.Id)
            .Skip((int)offset).Take(consulta.TamanhoPagina).Select(Projecao).ToListAsync(cancellationToken);
        return new(itens, total, consulta.Pagina, consulta.TamanhoPagina);
    }

    public async Task<CadastroClienteDto> BuscarAsync(Guid id, IReadOnlyCollection<string> unidades,
        CancellationToken cancellationToken)
    {
        var cadastro = await ObterAsync(id, unidades, cancellationToken);
        return await RespostaAsync(cadastro.Id, cancellationToken);
    }

    public async Task<CadastroClienteDto> CriarAsync(CriarCadastroDto entrada, IReadOnlyCollection<string> unidades,
        CancellationToken cancellationToken)
    {
        Validar(entrada);
        var versao = await VersaoAsync(cancellationToken);
        await ValidarUnidadeAsync(versao, entrada.TenantId, unidades, cancellationToken);
        Cliente? historico = null;
        if (entrada.Historico is { } vinculo)
        {
            Autorizar(vinculo.TenantId, unidades);
            if (vinculo.VersaoId == Guid.Empty || string.IsNullOrWhiteSpace(vinculo.ClienteId) ||
                vinculo.TenantId != entrada.TenantId || vinculo.VersaoId != versao)
                throw Invalido("O vínculo histórico deve corresponder à unidade e à versão publicada.");
            historico = await database.Clientes.AsNoTracking().SingleOrDefaultAsync(c =>
                c.VersaoId == vinculo.VersaoId && c.UnidadeId == vinculo.TenantId && c.Id == vinculo.ClienteId, cancellationToken)
                ?? throw Invalido("Cliente histórico inexistente.");
        }
        CadastroCliente cadastro;
        try { cadastro = new(versao, entrada.TenantId, entrada.Nome, entrada.Email, entrada.Telefone, historico); }
        catch (ArgumentException error) { throw Invalido(error.Message); }
        database.CadastrosClientes.Add(cadastro);
        await SalvarAsync(cancellationToken);
        return await RespostaAsync(cadastro.Id, cancellationToken);
    }

    public async Task<CadastroClienteDto> EditarAsync(Guid id, EditarCadastroDto entrada,
        IReadOnlyCollection<string> unidades, CancellationToken cancellationToken)
    {
        Validar(entrada);
        var cadastro = await ObterAsync(id, unidades, cancellationToken);
        ValidarToken(cadastro, entrada.VersaoEdicao);
        await ValidarUnidadeAsync(cadastro.UnidadeVersaoId, entrada.TenantId, unidades, cancellationToken);
        try { cadastro.AtualizarDados(cadastro.UnidadeVersaoId, entrada.TenantId, entrada.Nome, entrada.Email, entrada.Telefone); }
        catch (ArgumentException error) { throw Invalido(error.Message); }
        await SalvarAsync(cancellationToken);
        return await RespostaAsync(id, cancellationToken);
    }

    public async Task<CadastroClienteDto> AlterarStatusAsync(Guid id, StatusCadastroDto entrada,
        IReadOnlyCollection<string> unidades, CancellationToken cancellationToken)
    {
        var cadastro = await ObterAsync(id, unidades, cancellationToken);
        ValidarToken(cadastro, entrada.VersaoEdicao);
        Validar(entrada);
        if (!entrada.Ativo.HasValue) throw Invalido("Ativo é obrigatório.");
        cadastro.DefinirStatus(entrada.Ativo.Value);
        // Mesmo status também valida o token no banco e impede sucesso sobre uma versão já alterada.
        database.Entry(cadastro).Property(c => c.Ativo).IsModified = true;
        await SalvarAsync(cancellationToken);
        return await RespostaAsync(id, cancellationToken);
    }

    private async Task<Guid> VersaoAsync(CancellationToken cancellationToken)
    {
        BancoDemonstracao.Validar(database.Database.GetConnectionString());
        return await database.VersoesDataset.AsNoTracking().Where(v => v.HashSha256 == publicacao.Value.HashSha256)
            .Select(v => (Guid?)v.Id).SingleOrDefaultAsync(cancellationToken)
            ?? throw Invalido("O dataset publicado precisa estar carregado na demonstração.");
    }

    private async Task<CadastroCliente> ObterAsync(Guid id, IReadOnlyCollection<string> unidades, CancellationToken cancellationToken)
    {
        if (id == Guid.Empty) throw Invalido("ID obrigatório.");
        var versao = await VersaoAsync(cancellationToken);
        var cadastro = await database.CadastrosClientes.SingleOrDefaultAsync(c =>
            c.Id == id && c.UnidadeVersaoId == versao, cancellationToken)
            ?? throw new ErroGestaoException(TipoErroGestao.NaoEncontrado, "Cadastro não encontrado.");
        Autorizar(cadastro.UnidadeId, unidades);
        if (cadastro.HistoricoUnidadeId is { } origem) Autorizar(origem, unidades);
        return cadastro;
    }

    private async Task ValidarUnidadeAsync(Guid versao, string unidade, IReadOnlyCollection<string> unidades,
        CancellationToken cancellationToken)
    {
        if (!await database.Unidades.AnyAsync(u => u.VersaoId == versao && u.Id == unidade, cancellationToken))
            throw Invalido("Unidade inexistente na versão publicada.");
        Autorizar(unidade, unidades);
    }

    private Task<CadastroClienteDto> RespostaAsync(Guid id, CancellationToken cancellationToken) =>
        database.CadastrosClientes.AsNoTracking().Where(c => c.Id == id).Select(Projecao).SingleAsync(cancellationToken);

    private async Task SalvarAsync(CancellationToken cancellationToken)
    {
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            throw new ErroGestaoException(TipoErroGestao.Conflito, "O cadastro foi alterado. Recarregue antes de salvar.");
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ErroGestaoException(TipoErroGestao.Conflito, "Já existe um cadastro com esse vínculo histórico.");
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            throw Invalido("Referência de unidade ou histórico inválida.");
        }
    }

    private static void ValidarToken(CadastroCliente cadastro, Guid token)
    {
        if (token == Guid.Empty) throw Invalido("VersaoEdicao é obrigatória.");
        if (cadastro.VersaoEdicao != token)
            throw new ErroGestaoException(TipoErroGestao.Conflito, "O cadastro foi alterado. Recarregue antes de salvar.");
    }

    private static void Autorizar(string unidade, IReadOnlyCollection<string> unidades)
    {
        if (!unidades.Contains(unidade, StringComparer.Ordinal))
            throw new ErroGestaoException(TipoErroGestao.Proibido, "Acesso à unidade não autorizado.");
    }

    private static void Validar(object entrada)
    {
        var erros = new List<ValidationResult>();
        if (!Validator.TryValidateObject(entrada, new ValidationContext(entrada), erros, true))
            throw Invalido(string.Join(" ", erros.Select(e => e.ErrorMessage)));
    }

    private static ErroGestaoException Invalido(string mensagem) => new(TipoErroGestao.EntradaInvalida, mensagem);
}

