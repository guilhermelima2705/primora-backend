using System.Net;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Primora.Infrastructure.Persistence;

public static class BancoDemonstracao
{
    public const string Nome = "primora_gestao_demo";

    public static void Validar(string? conexao, IConfiguration? configuration = null)
    {
        if (string.IsNullOrWhiteSpace(conexao))
            throw new InvalidOperationException("Configure a conexão local de demonstração.");
        var opcoes = new NpgsqlConnectionStringBuilder(conexao);
        if (configuration?.GetValue<bool>("Gestao:Nuvem:Habilitada") == true)
        {
            var host = configuration!["Gestao:Nuvem:HostDireto"];
            var direto = (opcoes.Host ?? "").Replace("-pooler.", ".", StringComparison.Ordinal);
            if (string.IsNullOrWhiteSpace(host) || !host.StartsWith("ep-", StringComparison.Ordinal) ||
                !host.EndsWith(".neon.tech", StringComparison.Ordinal) || host.Contains("-pooler.") ||
                direto != host || opcoes.Database != Nome || opcoes.Port != 5432 || opcoes.SslMode != SslMode.VerifyFull)
                throw new InvalidOperationException("Destino de demonstração na nuvem não autorizado.");
            return;
        }
        var local = string.Equals(opcoes.Host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            IPAddress.TryParse(opcoes.Host, out var endereco) && IPAddress.IsLoopback(endereco);
        if (!local || opcoes.Port != 5433 || opcoes.Database != Nome)
            throw new InvalidOperationException("Operação permitida somente em primora_gestao_demo, no loopback local e porta 5433.");
    }
}
