using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Primora.Domain.Entities;

namespace Primora.Infrastructure.Persistence.Configurations;

public sealed class CadastroClienteConfiguration : IEntityTypeConfiguration<CadastroCliente>
{
    public void Configure(EntityTypeBuilder<CadastroCliente> builder)
    {
        builder.ToTable("cadastros_clientes", table =>
        {
            table.HasCheckConstraint("ck_cadastros_nome", "length(btrim(nome)) BETWEEN 1 AND 200");
            table.HasCheckConstraint("ck_cadastros_datas", "atualizado_em >= criado_em");
            table.HasCheckConstraint("ck_cadastros_historico", """
                (historico_versao_id IS NULL AND historico_unidade_id IS NULL AND historico_cliente_id IS NULL)
                OR (historico_versao_id IS NOT NULL AND historico_unidade_id IS NOT NULL AND historico_cliente_id IS NOT NULL)
                """);
        });
        builder.HasKey(x => x.Id).HasName("pk_cadastros_clientes");
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.UnidadeVersaoId).HasColumnName("unidade_versao_id");
        builder.Property(x => x.UnidadeId).HasColumnName("unidade_id").HasColumnType("text").IsRequired();
        builder.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(200).IsRequired();
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
        builder.Property(x => x.Telefone).HasColumnName("telefone").HasMaxLength(30);
        builder.Property(x => x.Ativo).HasColumnName("ativo").HasDefaultValue(true);
        builder.Property(x => x.CriadoEm).HasColumnName("criado_em").HasColumnType("timestamp with time zone");
        builder.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em").HasColumnType("timestamp with time zone");
        builder.Property(x => x.VersaoEdicao).HasColumnName("versao_edicao").IsConcurrencyToken();
        builder.Property(x => x.HistoricoVersaoId).HasColumnName("historico_versao_id");
        builder.Property(x => x.HistoricoUnidadeId).HasColumnName("historico_unidade_id").HasColumnType("text");
        builder.Property(x => x.HistoricoClienteId).HasColumnName("historico_cliente_id").HasColumnType("text");
        builder.HasOne(x => x.Unidade).WithMany()
            .HasForeignKey(x => new { x.UnidadeVersaoId, x.UnidadeId })
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_cadastros_unidade");
        builder.HasOne(x => x.ClienteHistorico).WithMany()
            .HasForeignKey(x => new { x.HistoricoVersaoId, x.HistoricoUnidadeId, x.HistoricoClienteId })
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_cadastros_historico");
        builder.HasIndex(x => new { x.HistoricoVersaoId, x.HistoricoUnidadeId, x.HistoricoClienteId })
            .IsUnique().HasDatabaseName("ux_cadastros_historico");
        builder.HasIndex(x => new { x.UnidadeVersaoId, x.UnidadeId, x.Ativo })
            .HasDatabaseName("ix_cadastros_unidade_status");
    }
}
