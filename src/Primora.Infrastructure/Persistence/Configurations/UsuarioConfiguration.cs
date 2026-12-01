using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Primora.Domain.Entities;
namespace Primora.Infrastructure.Persistence.Configurations;
public sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("usuarios");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        b.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(100).IsRequired();
        b.Property(x => x.NomeNormalizado).HasColumnName("nome_normalizado").HasMaxLength(100).IsRequired();
        b.HasIndex(x => x.NomeNormalizado).IsUnique();
        b.Property(x => x.SenhaHash).HasColumnName("senha_hash").HasMaxLength(300).IsRequired();
        b.Property(x => x.Perfil).HasColumnName("perfil").HasMaxLength(30).IsRequired();
        b.Property(x => x.Ativo).HasColumnName("ativo");
        b.Property(x => x.CriadoEm).HasColumnName("criado_em");
    }
}
public sealed class UsuarioUnidadeConfiguration : IEntityTypeConfiguration<UsuarioUnidade>
{
    public void Configure(EntityTypeBuilder<UsuarioUnidade> b)
    {
        b.ToTable("usuario_unidades");
        b.HasKey(x => new { x.UsuarioId, x.VersaoId, x.UnidadeId });
        b.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        b.Property(x => x.VersaoId).HasColumnName("versao_id");
        b.Property(x => x.UnidadeId).HasColumnName("unidade_id");
        b.HasOne(x => x.Usuario).WithMany(x => x.Unidades).HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Unidade).WithMany().HasForeignKey(x => new { x.VersaoId, x.UnidadeId }).OnDelete(DeleteBehavior.Restrict);
    }
}
