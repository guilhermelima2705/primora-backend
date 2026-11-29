using Primora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Primora.Domain.Entities;

namespace Primora.IntegrationTests;

public sealed class BancoDemonstracaoTests
{
    [Fact]
    public async Task Gravar_cadastro_em_destino_externo_falha_antes_de_conectar()
    {
        using var database = new PrimoraDbContext(new DbContextOptionsBuilder<PrimoraDbContext>()
            .UseNpgsql("Host=ep-inexistente.neon.tech;Database=primora;Username=unused").Options);
        database.CadastrosClientes.Add(new CadastroCliente(Guid.NewGuid(), "unidade", "Teste"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync());
    }

    [Fact]
    public async Task Conexao_sobrescrita_e_bloqueada_antes_da_rede()
    {
        using var database = new PrimoraDbContext(new DbContextOptionsBuilder<PrimoraDbContext>()
            .UseNpgsql("Host=localhost;Port=5433;Database=primora_gestao_demo;Username=unused")
            .AddInterceptors(new ConexaoDemonstracaoInterceptor()).Options);
        database.Database.SetConnectionString("Host=ep-inexistente.neon.tech;Database=primora;Username=unused");
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.Database.OpenConnectionAsync());
    }

    [Theory]
    [InlineData("Host=127.0.0.1;Port=5433;Database=primora_gestao_demo")]
    [InlineData("Host=localhost;Port=5433;Database=primora_gestao_demo")]
    [InlineData("Host=::1;Port=5433;Database=primora_gestao_demo")]
    public void Aceita_apenas_banco_demo_loopback(string connection) => BancoDemonstracao.Validar(connection);

    [Theory]
    [InlineData("Host=ep-example.neon.tech;Port=5433;Database=primora_gestao_demo")]
    [InlineData("Host=127.0.0.1;Port=5433;Database=primora")]
    [InlineData("Host=localhost;Port=5432;Database=primora_gestao_demo")]
    [InlineData("Host=localhost.example.com;Port=5433;Database=primora_gestao_demo")]
    [InlineData("")]
    public void Rejeita_destinos_externos_e_banco_local_original(string connection) =>
        Assert.Throws<InvalidOperationException>(() => BancoDemonstracao.Validar(connection));
}
