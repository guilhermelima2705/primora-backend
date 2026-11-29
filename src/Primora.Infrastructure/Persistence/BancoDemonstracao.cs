using System.Net;
using Npgsql;

namespace Primora.Infrastructure.Persistence;

public static class BancoDemonstracao
{
    public const string Nome = "primora_gestao_demo";

    public static void Validar(string? conexao)
    {
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Configure a conexão local de demonstração.");
        var opcoes = new NpgsqlConnectionStringBuilder(conexao);
        var local = string.Equals(opcoes.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            IPAddress.TryParse(opcoes.Host, out var endereco) && IPAddress.IsLoopback(endereco);
        if (!local || opcoes.Port != 5433 || opcoes.Database != Nome)
            throw new InvalidOperationException("Operação permitida somente em primora_gestao_demo, no loopback local e porta 5433.");
    }
}
