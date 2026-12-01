using System.Data.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Primora.Infrastructure.Persistence;

public sealed class ConexaoDemonstracaoInterceptor(IConfiguration? configuration = null) : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(DbConnection connection,
        ConnectionEventData eventData, InterceptionResult result)
    {
        BancoDemonstracao.Validar(connection.ConnectionString, configuration);
        return result;
    }

    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
        ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
    {
        BancoDemonstracao.Validar(connection.ConnectionString, configuration);
        return ValueTask.FromResult(result);
    }
}
