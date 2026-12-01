using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Primora.Api.Gestao;
using Primora.Domain.Entities;
using Primora.Infrastructure.Persistence;
namespace Primora.IntegrationTests;
public sealed class NuvemTests
{
    private static IConfiguration Config(bool enabled = true) => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
    {
        ["Gestao:Habilitada"]="true", ["Gestao:Nuvem:Habilitada"]=enabled.ToString(),
        ["Gestao:Nuvem:HostDireto"]="ep-exemplo.sa-east-1.aws.neon.tech"
    }).Build();
    [Theory]
    [InlineData("Production", true, true)]
    [InlineData("Production", false, false)]
    [InlineData("Development", false, true)]
    [InlineData("Staging", true, false)]
    public void Habilitacao_exige_ambiente_e_opt_in(string ambiente, bool nuvem, bool esperado) =>
        Assert.Equal(esperado, AcessoGestao.Habilitado(Config(nuvem), new Ambiente { EnvironmentName=ambiente }));
    [Theory]
    [InlineData("ep-exemplo.sa-east-1.aws.neon.tech", "primora_gestao_demo", "VerifyFull", true)]
    [InlineData("ep-exemplo-pooler.sa-east-1.aws.neon.tech", "primora_gestao_demo", "VerifyFull", true)]
    [InlineData("ep-outro.sa-east-1.aws.neon.tech", "primora_gestao_demo", "VerifyFull", false)]
    [InlineData("ep-exemplo.sa-east-1.aws.neon.tech", "primora", "VerifyFull", false)]
    [InlineData("ep-exemplo.sa-east-1.aws.neon.tech", "primora_gestao_demo", "Require", false)]
    public void Destino_nuvem_exige_host_exato_banco_demo_e_TLS(string host, string banco, string ssl, bool permitido)
    {
        var conexao=$"Host={host};Port=5432;Database={banco};SSL Mode={ssl}";
        if (permitido) BancoDemonstracao.Validar(conexao, Config());
        else Assert.Throws<InvalidOperationException>(() => BancoDemonstracao.Validar(conexao, Config()));
        Assert.Throws<InvalidOperationException>(() => BancoDemonstracao.Validar(conexao));
    }
    [Fact]
    public void Usuario_normaliza_identificacao_e_preserva_hash_sem_senha()
    {
        var usuario=new Usuario(" Admin ", "hash-de-teste");
        Assert.Equal("ADMIN", usuario.NomeNormalizado);
        Assert.True(usuario.Ativo);
        Assert.Equal(TimeSpan.Zero,usuario.CriadoEm.Offset);
        Assert.NotEqual(Guid.Empty,usuario.Id);
        Assert.Throws<ArgumentException>(()=>new Usuario(" ","hash"));
    }
    [Fact]
    public void Emissor_nuvem_nao_aceita_identidade_local() => Assert.NotEqual(AcessoGestao.Emissor(Config()), AcessoGestao.Emissor(Config(false)));
    [Theory]
    [InlineData("Production", true, "https", "https")]
    [InlineData("Production", false, "https", "http")]
    [InlineData("Development", true, "https", "http")]
    [InlineData("Production", true, "http", "http")]
    [InlineData("Production", true, "https,http", "http")]
    public void Proxy_preserva_HTTPS_em_links_apenas_no_modo_autorizado(string ambiente, bool proxy, string protocolo, string esperado)
    {
        var config=new ConfigurationBuilder().AddConfiguration(Config()).AddInMemoryCollection(new Dictionary<string,string?> { ["Hosting:TlsTerminatedByProxy"]=proxy.ToString() }).Build();
        var context=new DefaultHttpContext();context.Request.Scheme="http";context.Request.Headers["X-Forwarded-Proto"]=protocolo;
        AcessoGestao.AplicarHttpsDoProxy(context,config,new Ambiente { EnvironmentName=ambiente });
        Assert.Equal(esperado,context.Request.Scheme);
    }
    private sealed class Ambiente : IHostEnvironment
    {
        public string EnvironmentName {get;set;}="Production";
        public string ApplicationName {get;set;}="Test";
        public string ContentRootPath {get;set;}=".";
        public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
    }
}