using Microsoft.EntityFrameworkCore;
using Primora.Domain.Entities;

namespace Primora.Infrastructure.Persistence;

public sealed class PrimoraDbContext(DbContextOptions<PrimoraDbContext> options) : DbContext(options)
{
    public DbSet<CadastroCliente> CadastrosClientes => Set<CadastroCliente>();

    public DbSet<VersaoDataset> VersoesDataset => Set<VersaoDataset>();
    public DbSet<Unidade> Unidades => Set<Unidade>();
    public DbSet<IndicadoresUnidade> IndicadoresUnidades => Set<IndicadoresUnidade>();
    public DbSet<SerieEngajamentoUnidade> SeriesEngajamento => Set<SerieEngajamentoUnidade>();
    public DbSet<SerieFunilUnidade> SeriesFunil => Set<SerieFunilUnidade>();
    public DbSet<FatorRiscoUnidade> FatoresRisco => Set<FatorRiscoUnidade>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<HistoricoSaudeCliente> HistoricosSaude => Set<HistoricoSaudeCliente>();
    public DbSet<EventoCliente> EventosClientes => Set<EventoCliente>();

    private void ValidarEscritaAdministrativa()
    {
        if (ChangeTracker.Entries<CadastroCliente>().Any(entry => entry.State == EntityState.Deleted))
            throw new InvalidOperationException("Cadastros administrativos devem ser desativados.");
        if (ChangeTracker.Entries<CadastroCliente>().Any(entry => entry.State is
            EntityState.Added or EntityState.Modified))
            BancoDemonstracao.Validar(Database.GetConnectionString());
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidarEscritaAdministrativa();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ValidarEscritaAdministrativa();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("public");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PrimoraDbContext).Assembly);
    }
}
