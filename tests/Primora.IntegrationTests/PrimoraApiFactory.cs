using Primora.Application.Autenticacao;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Primora.Application.Health;
using Primora.Infrastructure.Persistence;

namespace Primora.IntegrationTests;

public sealed class PrimoraApiFactory(bool available = true, bool realDatabase = false,
    string environment = "Development") : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string,string?>
            {
                ["Gestao:Habilitada"]="false",
                ["Gestao:Login:Usuario"]="teste-local",
                ["Gestao:Login:SenhaHash"]=SenhaDemonstracao.CriarHash(Guid.NewGuid().ToString("N")),
                ["Gestao:Login:Unidades"]="vetor-sul,vetor-centro-oeste,vetor-norte,vetor-litoral"
            }));
        if (realDatabase)
        {
            // Validação antes de qualquer teste que possa gravar fixtures.
            var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Primora");
            BancoDemonstracao.Validar(connection);
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:Primora"] = connection }));
        }
        if (!realDatabase)
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Primora"] = "Host=localhost;Database=unused;Username=unused"
                }));
        }
        builder.ConfigureServices(services =>
        {
            services.AddControllers().AddApplicationPart(typeof(TestFailuresController).Assembly);
            if (realDatabase)
                services.AddDbContext<PrimoraDbContext>(options =>
                    options.AddInterceptors(new ConexaoDemonstracaoInterceptor()));
            if (!realDatabase)
            {
                services.RemoveAll<IDatabaseAvailability>();
                services.AddScoped<IDatabaseAvailability>(_ => new DatabaseStub(available));
            }
        });
    }

    private sealed class DatabaseStub(bool available) : IDatabaseAvailability
    {
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(available);
        }
    }
}
