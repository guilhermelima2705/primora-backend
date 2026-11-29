using Primora.Application.Autenticacao;

namespace Primora.UnitTests;

public sealed class SenhaDemonstracaoTests
{
    [Fact]
    public void Hash_usa_salt_aleatorio_e_confere_sem_persistir_senha()
    {
        var senha = Guid.NewGuid().ToString("N");
        var primeiro = SenhaDemonstracao.CriarHash(senha);
        var segundo = SenhaDemonstracao.CriarHash(senha);
        Assert.NotEqual(primeiro,segundo);
        Assert.DoesNotContain(senha,primeiro);
        Assert.True(SenhaDemonstracao.FormatoValido(primeiro));
        Assert.True(SenhaDemonstracao.Verificar(senha,primeiro));
        Assert.False(SenhaDemonstracao.Verificar("incorreta",primeiro));
    }

    [Theory]
    [InlineData("")]
    [InlineData("PBKDF2-SHA256$1$invalid$invalid")]
    [InlineData("PBKDF2-SHA256$600000$invalid$invalid")]
    public void Hash_malformado_nao_e_aceito(string valor)
    {
        Assert.False(SenhaDemonstracao.FormatoValido(valor));
        Assert.False(SenhaDemonstracao.Verificar("qualquer",valor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(257)]
    public void Configuracao_da_senha_exige_tamanho_adequado(int tamanho) =>
        Assert.Throws<ArgumentException>(() => SenhaDemonstracao.CriarHash(new string('a',tamanho)));
}

