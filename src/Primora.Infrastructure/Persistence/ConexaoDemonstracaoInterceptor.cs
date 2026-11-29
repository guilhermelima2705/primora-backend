using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Primora.Infrastructure.Persistence;

public sealed class ConexaoDemonstracaoInterceptor : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(DbConnection connection,
        ConnectionEventData eventData, InterceptionResult result)
    {
        BancoDemonstracao.Validar(connection.ConnectionString);
        return result;
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
        ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        BancoDemonstracao.Validar(connection.ConnectionString);
        return ValueTask.FromResult(result);
    }
}
