using System.ComponentModel.DataAnnotations;
using Primora.Application.Gestao;
using Primora.Domain.Entities;

namespace Primora.UnitTests;

public sealed class GestaoContratosTests
{
    [Fact]
    public void Reativar_gera_nova_versao_e_preserva_criacao()
    {
        var cadastro = new CadastroCliente(Guid.NewGuid(),"unidade","Nome");
        var criado = cadastro.CriadoEm;
        cadastro.DefinirStatus(false);
        var anterior = cadastro.VersaoEdicao;
        cadastro.DefinirStatus(true);
        Assert.True(cadastro.Ativo);
        Assert.NotEqual(anterior,cadastro.VersaoEdicao);
        Assert.Equal(criado,cadastro.CriadoEm);
        Assert.Equal(TimeSpan.Zero,cadastro.AtualizadoEm.Offset);
    }

    [Theory]
    [InlineData(0,20)]
    [InlineData(1,0)]
    [InlineData(1,101)]
    public void Paginacao_invalida_e_rejeitada(int pagina,int tamanho)
    {
        var consulta = new ConsultaCadastros { Pagina=pagina,TamanhoPagina=tamanho };
        Assert.False(Validator.TryValidateObject(consulta,new ValidationContext(consulta),[],true));
    }
}

