using Primora.Domain.Entities;

namespace Primora.UnitTests;

public sealed class CadastroClienteTests
{
    private static CadastroCliente Novo(string nome = "Cliente", string? email = null, string? telefone = null) =>
        new(Guid.NewGuid(), "unidade", nome, email, telefone);

    [Fact]
    public void Cadastro_preserva_campos_opcionais_identidade_e_UTC()
    {
        var cadastro = Novo(" Cliente ", " contato@example.com ", " +55 (61) 99999-0000 ");
        Assert.NotEqual(Guid.Empty, cadastro.Id);
        Assert.NotEqual(Guid.Empty, cadastro.VersaoEdicao);
        Assert.Equal("Cliente", cadastro.Nome);
        Assert.Equal("contato@example.com", cadastro.Email);
        Assert.Equal("+55 (61) 99999-0000", cadastro.Telefone);
        Assert.True(cadastro.Ativo);
        Assert.Equal(TimeSpan.Zero, cadastro.CriadoEm.Offset);
        Assert.Equal(cadastro.CriadoEm, cadastro.AtualizadoEm);
        Assert.Null(cadastro.HistoricoVersaoId);
        Assert.Null(Novo(email: " ", telefone: "").Email);
        Assert.Null(Novo().Telefone);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Nome_vazio_e_rejeitado(string nome) => Assert.Throws<ArgumentException>(() => Novo(nome));

    [Fact]
    public void Nome_respeita_limite_de_200()
    {
        Assert.Equal(200, Novo(new string('A', 200)).Nome.Length);
        Assert.Throws<ArgumentException>(() => Novo(new string('A', 201)));
    }

    [Theory]
    [InlineData("invalido")]
    [InlineData("Nome <contato@example.com>")]
    public void Email_invalido_e_rejeitado(string email) =>
        Assert.Throws<ArgumentException>(() => Novo(email: email));

    [Fact]
    public void Referencias_e_contatos_respeitam_validacao()
    {
        Assert.Throws<ArgumentException>(() => new CadastroCliente(Guid.Empty, "unidade", "Nome"));
        Assert.Throws<ArgumentException>(() => new CadastroCliente(Guid.NewGuid(), " ", "Nome"));
        Assert.Throws<ArgumentException>(() => Novo(telefone: new string('1', 31)));
        Assert.Throws<ArgumentException>(() => Novo(email: new string('a', 250) + "@x.com"));
    }

    [Fact]
    public void Edicao_e_desativacao_preservam_identidade_datas_e_historico()
    {
        var versao = Guid.NewGuid();
        var historico = new Cliente(versao, "unidade", "cliente-historico", "Nome original", 1);
        var cadastro = new CadastroCliente(versao, "unidade", historico.Nome, historico: historico);
        var criado = cadastro.CriadoEm;
        var token = cadastro.VersaoEdicao;
        cadastro.AtualizarDados(versao, "outra-unidade", "Nome novo");
        Assert.NotEqual(token, cadastro.VersaoEdicao);
        Assert.Equal(criado, cadastro.CriadoEm);
        Assert.Equal(versao, cadastro.HistoricoVersaoId);
        Assert.Equal("unidade", cadastro.HistoricoUnidadeId);
        Assert.Equal(historico.Id, cadastro.HistoricoClienteId);
        Assert.Equal("Nome original", historico.Nome);
        token = cadastro.VersaoEdicao;
        cadastro.Desativar();
        Assert.False(cadastro.Ativo);
        Assert.NotEqual(token, cadastro.VersaoEdicao);
        token = cadastro.VersaoEdicao;
        cadastro.Desativar();
        Assert.Equal(token, cadastro.VersaoEdicao);
        Assert.Equal(TimeSpan.Zero, cadastro.AtualizadoEm.Offset);
    }

    [Fact]
    public void Edicao_invalida_nao_muda_campos()
    {
        var cadastro = Novo();
        var token = cadastro.VersaoEdicao;
        Assert.Throws<ArgumentException>(() => cadastro.AtualizarDados(Guid.NewGuid(), "outra", "Novo", "invalido"));
        Assert.Equal("Cliente", cadastro.Nome);
        Assert.Equal("unidade", cadastro.UnidadeId);
        Assert.Equal(token, cadastro.VersaoEdicao);
    }

    [Fact]
    public void Vinculo_inicial_exige_unidade_completa()
    {
        var historico = new Cliente(Guid.NewGuid(), "unidade", "id", "Cliente", 1);
        Assert.Throws<ArgumentException>(() =>
            new CadastroCliente(Guid.NewGuid(), "unidade", "Cliente", historico: historico));
    }
}
