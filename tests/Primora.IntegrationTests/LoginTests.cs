using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Primora.Api.Gestao;
using Primora.Application.Autenticacao;
using Primora.Application.Dataset;

namespace Primora.IntegrationTests;

public sealed class LoginTests : IAsyncLifetime
{
    private readonly string senha = Guid.NewGuid().ToString("N");
    private PrimoraApiFactory root = null!;
    private WebApplicationFactory<Program> factory = null!;
    private HttpClient client = null!;

    public Task InitializeAsync()
    {
        root = new PrimoraApiFactory(realDatabase:true);
        factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_,config) =>
            config.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Gestao:Habilitada"]="true",
                ["Gestao:SigningKey"]=Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
                ["Gestao:Login:Usuario"]="operador-teste",
                ["Gestao:Login:SenhaHash"]=SenhaDemonstracao.CriarHash(senha),
                ["Gestao:Login:Unidades"]="vetor-sul"
            })));
        client = factory.CreateClient(new() { BaseAddress=new Uri("https://localhost"),AllowAutoRedirect=false });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        client.Dispose();
        await factory.DisposeAsync();
        await root.DisposeAsync();
    }

    [Fact]
    public async Task Login_bloqueia_endereco_externo_mesmo_com_cabecalho_falso()
    {
        await using var externo=factory.WithWebHostBuilder(builder=>builder.ConfigureServices(services=>
            services.AddSingleton<IStartupFilter,EnderecoExternoTeste>()));
        using var clienteExterno=externo.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        clienteExterno.DefaultRequestHeaders.Add("X-Forwarded-For","127.0.0.1");
        var response=await clienteExterno.PostAsJsonAsync("/auth/login",new {usuario="operador-teste",senha});
        Assert.Equal(HttpStatusCode.Forbidden,response.StatusCode);
    }
    private Task<HttpResponseMessage> Login(string? usuario = null,string? password = null) =>
        client.PostAsJsonAsync("/auth/login",new { usuario=usuario ?? "operador-teste",senha=password ?? senha });

    [Fact]
    public async Task Login_emite_jwt_de_uma_hora_e_restringe_unidades()
    {
        var antes=DateTime.UtcNow;
        var response=await Login();
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("no-store",response.Headers.CacheControl!.ToString());
        var sessao=(await response.Content.ReadFromJsonAsync<LoginResposta>())!;
        Assert.Equal("Bearer",sessao.TokenType);
        Assert.InRange(sessao.ExpiraEm,antes.AddHours(1).AddSeconds(-1),DateTime.UtcNow.AddHours(1).AddSeconds(1));
        var jwt=new JwtSecurityTokenHandler().ReadJwtToken(sessao.AccessToken);
        Assert.Contains(jwt.Claims,c=>c.Type=="role" && c.Value=="Administrador");
        Assert.Equal(["vetor-sul"],jwt.Claims.Where(c=>c.Type=="unidade").Select(c=>c.Value).ToArray());
        client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",sessao.AccessToken);
        var unidades=(await client.GetFromJsonAsync<UnidadeDto[]>("/unidades"))!;
        Assert.Equal("vetor-sul",Assert.Single(unidades).Id);
        var clientes=(await client.GetFromJsonAsync<ClienteDto[]>("/clientes"))!;
        Assert.NotEmpty(clientes);
        Assert.All(clientes,c=>Assert.Equal("vetor-sul",c.TenantId));
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/gestao/clientes?tenantId=vetor-norte")).StatusCode);
    }

    [Fact]
    public async Task Credenciais_invalidas_nao_revelam_o_campo_incorreto()
    {
        var usuarioErrado=await Login(usuario:"inexistente");
        var senhaErrada=await Login(password:"incorreta");
        Assert.Equal(HttpStatusCode.Unauthorized,usuarioErrado.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,senhaErrada.StatusCode);
        var um=await usuarioErrado.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>();
        var dois=await senhaErrada.Content.ReadFromJsonAsync<System.Text.Json.Nodes.JsonObject>();
        Assert.Equal(um!["title"]!.ToString(),dois!["title"]!.ToString());
        Assert.DoesNotContain(senha,await senhaErrada.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("","")]
    [InlineData("operador-teste","")]
    [InlineData("","senha")]
    public async Task Campos_obrigatorios(string usuario,string password) =>
        Assert.Equal(HttpStatusCode.BadRequest,(await Login(usuario,password)).StatusCode);

    [Fact]
    public async Task Tentativas_limitadas_sem_fila()
    {
        for(var i=0;i<5;i++)
            Assert.Equal(HttpStatusCode.Unauthorized,(await Login(password:"incorreta")).StatusCode);
        var limitado=await Login();
        Assert.Equal(HttpStatusCode.TooManyRequests,limitado.StatusCode);
        Assert.Equal("60",limitado.Headers.RetryAfter!.ToString());
    }

    [Theory]
    [InlineData("/unidades")]
    [InlineData("/clientes")]
    [InlineData("/gestao/clientes")]
    public async Task Consultas_locais_exigem_token(string caminho) =>
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync(caminho)).StatusCode);

    [Fact]
    public async Task Login_exige_https_e_health_permanece_disponivel()
    {
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PostAsJsonAsync("http://localhost/auth/login",
            new {usuario="operador-teste",senha})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
    }
}

public sealed class LoginProducaoTests
{
    [Theory]
    [InlineData("Development",false)]
    [InlineData("Production",false)]
    [InlineData("Production",true)]
    public async Task Login_nao_e_exposto_fora_da_demonstracao(string environment,bool enabled)
    {
        await using var root = new PrimoraApiFactory(environment:environment);
        await using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_,config) =>
            config.AddInMemoryCollection(new Dictionary<string,string?>
            { ["Gestao:Habilitada"]=enabled.ToString(),["Hosting:TlsTerminatedByProxy"]="true" })));
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync("/auth/login",new {usuario="teste",senha="teste"})).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
    }
}


public sealed class ConsultasPublicasProducaoTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Producao_mantem_arrays_academicos_publicos_no_banco_local(bool flag)
    {
        await using var root=new PrimoraApiFactory(realDatabase:true,environment:"Production");
        await using var factory=root.WithWebHostBuilder(builder=>builder.ConfigureAppConfiguration((_,config)=>
            config.AddInMemoryCollection(new Dictionary<string,string?>
            { ["Gestao:Habilitada"]=flag.ToString(),["Hosting:TlsTerminatedByProxy"]="true" })));
        using var client=factory.CreateClient(new(){BaseAddress=new Uri("https://localhost")});
        Assert.Equal(4,(await client.GetFromJsonAsync<UnidadeDto[]>("/unidades"))!.Length);
        Assert.Equal(3,(await client.GetFromJsonAsync<ClienteDto[]>("/clientes"))!.Length);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync("/auth/login",new {usuario="teste",senha="teste"})).StatusCode);
    }
}
internal sealed class EnderecoExternoTeste : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, seguinte) =>
        {
            context.Connection.RemoteIpAddress=IPAddress.Parse("192.0.2.10");
            return seguinte();
        });
        next(app);
    };
}