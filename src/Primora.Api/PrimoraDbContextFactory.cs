using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Primora.Infrastructure.Persistence;

namespace Primora.Api;

public sealed class PrimoraDbContextFactory : IDesignTimeDbContextFactory<PrimoraDbContext>
{
    public PrimoraDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        var connection = configuration.GetConnectionString("Primora");
        BancoDemonstracao.Validar(connection, configuration);
        return new PrimoraDbContext(new DbContextOptionsBuilder<PrimoraDbContext>().UseNpgsql(connection)
            .AddInterceptors(new ConexaoDemonstracaoInterceptor(configuration)).Options, configuration);
    }
}
