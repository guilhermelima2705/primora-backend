using Microsoft.EntityFrameworkCore;
using Primora.Domain.Entities;
using Primora.Infrastructure.Persistence;

namespace Primora.Infrastructure.Importacao;

public sealed class CargaCadastrosDemonstracao(PrimoraDbContext database)
{
    public async Task<int> ExecutarAsync(string hashSha256, CancellationToken cancellationToken = default)
    {
        BancoDemonstracao.Validar(database.Database.GetConnectionString());
        if (database.ChangeTracker.HasChanges())
            throw new InvalidOperationException("A carga administrativa exige contexto sem alterações pendentes.");

        var outer = database.Database.CurrentTransaction;
        await using var owned = outer is null ? await database.Database.BeginTransactionAsync(cancellationToken) : null;
        var transaction = outer ?? owned!;
        var savepoint = "cadastros_" + Guid.NewGuid().ToString("N");
        if (outer is not null) await transaction.CreateSavepointAsync(savepoint, cancellationToken);
        var novos = Array.Empty<CadastroCliente>();
        try
        {
            // Serializa cargas concorrentes no banco isolado.
            await database.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(715920261121)", cancellationToken);
            var versao = await database.VersoesDataset.AsNoTracking()
                .SingleAsync(x => x.HashSha256 == hashSha256, cancellationToken);
            var clientes = await database.Clientes.AsNoTracking().Where(x => x.VersaoId == versao.Id)
                .OrderBy(x => x.OrdemOrigem).ToListAsync(cancellationToken);
            var vinculados = await database.CadastrosClientes.AsNoTracking()
                .Where(x => x.HistoricoVersaoId == versao.Id)
                .Select(x => new { x.HistoricoUnidadeId, x.HistoricoClienteId }).ToListAsync(cancellationToken);
            novos = clientes.Where(cliente => !vinculados.Any(vinculo =>
                    vinculo.HistoricoUnidadeId == cliente.UnidadeId && vinculo.HistoricoClienteId == cliente.Id))
                .Select(cliente => new CadastroCliente(cliente.VersaoId, cliente.UnidadeId, cliente.Nome, historico: cliente))
                .ToArray();
            database.CadastrosClientes.AddRange(novos);
            await database.SaveChangesAsync(cancellationToken);
            if (owned is not null) await owned.CommitAsync(cancellationToken);
            else await transaction.ReleaseSavepointAsync(savepoint, cancellationToken);
            return novos.Length;
        }
        catch
        {
            if (owned is not null) await owned.RollbackAsync(CancellationToken.None);
            else await transaction.RollbackToSavepointAsync(savepoint, CancellationToken.None);
            foreach (var cadastro in novos) database.Entry(cadastro).State = EntityState.Detached;
            throw;
        }
    }
}
