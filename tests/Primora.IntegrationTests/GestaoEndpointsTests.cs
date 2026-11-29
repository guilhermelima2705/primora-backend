using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Primora.Application.Gestao;
using Primora.Application.Importacao;
using Primora.Infrastructure.Importacao;
using Primora.Infrastructure.Persistence;
using Primora.Tests.Fixtures;

namespace Primora.IntegrationTests;

[Trait("Category", "PostgreSQL")]
public sealed class GestaoEndpointsTests : IAsyncLifetime
{
    private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
    private PrimoraDbContext database = null!;
    private IDbContextTransaction transaction = null!;
    private PrimoraApiFactory root = null!;
    private WebApplicationFactory<Program> factory = null!;
    private HttpClient client = null!;
    private Guid version;

    public async Task InitializeAsync()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Primora");
        BancoDemonstracao.Validar(connection);
        database = new PrimoraDbContext(new DbContextOptionsBuilder<PrimoraDbContext>()
            .UseNpgsql(connection).AddInterceptors(new ConexaoDemonstracaoInterceptor()).Options);
        transaction = await database.Database.BeginTransactionAsync();
        var imported = await new EfDatasetImportador(database, new LeitorDataset())
            .ImportarAsync(DatasetFixture.Bytes(DatasetFixture.Create()), "fixture-gestao.json");
        version = imported.VersaoId;
        database.ChangeTracker.Clear();
        root = new PrimoraApiFactory(realDatabase: true);
        factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Gestao:Habilitada"] = "true",
                ["Gestao:SigningKey"] = Convert.ToBase64String(key),
                ["DatasetPublicacao:HashSha256"] = imported.HashSha256
            }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<PrimoraDbContext>();
                services.AddSingleton(database);
            });
        });
        client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        Login();
    }

    public async Task DisposeAsync()
    {
        await transaction.RollbackAsync();
        await transaction.DisposeAsync();
        client.Dispose();
        await factory.DisposeAsync();
        await root.DisposeAsync();
        await database.DisposeAsync();
    }

    private void Login(string role = "Administrador", string[]? units = null, bool expired = false, byte[]? signingKey = null)
    {
        var claims = new List<Claim> { new("sub","teste"), new("role",role) };
        claims.AddRange((units ?? ["unidade-a","unidade-b"]).Select(u => new Claim("unidade",u)));
        var token = new JwtSecurityToken("primora-gestao-local","primora-gestao-demo",claims,
            DateTime.UtcNow.AddHours(-2), expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddMinutes(15),
            new SigningCredentials(new SymmetricSecurityKey(signingKey ?? key),SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",new JwtSecurityTokenHandler().WriteToken(token));
    }

    private async Task<CadastroClienteDto> Criar(string nome = "Cliente de teste", string unidade = "unidade-a")
    {
        var response = await client.PostAsJsonAsync("/gestao/clientes", new CriarCadastroDto(nome,unidade,"teste@example.com"));
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        var dto = (await response.Content.ReadFromJsonAsync<CadastroClienteDto>())!;
        Assert.EndsWith("/gestao/clientes/" + dto.Id,response.Headers.Location!.ToString());
        return dto;
    }

    [Fact]
    public async Task Cadastro_consulta_edicao_status_e_concorrencia()
    {
        var academicBefore = await Snapshot();
        var dto = await Criar();
        Assert.True(dto.Ativo);
        Assert.NotEqual(Guid.Empty,dto.Id);
        Assert.Null(dto.Historico);
        Assert.Equal(TimeSpan.Zero,dto.CriadoEm.Offset);
        Assert.Equal(dto,await client.GetFromJsonAsync<CadastroClienteDto>("/gestao/clientes/" + dto.Id));
        var edit = await client.PutAsJsonAsync("/gestao/clientes/" + dto.Id,
            new EditarCadastroDto(dto.VersaoEdicao,"Nome editado","unidade-b",null,"999"));
        Assert.Equal(HttpStatusCode.OK,edit.StatusCode);
        var edited = (await edit.Content.ReadFromJsonAsync<CadastroClienteDto>())!;
        Assert.NotEqual(dto.VersaoEdicao,edited.VersaoEdicao);
        Assert.Equal("unidade-b",edited.TenantId);
        var stale = await client.PutAsJsonAsync("/gestao/clientes/" + dto.Id,
            new EditarCadastroDto(dto.VersaoEdicao,"Perdido","unidade-a"));
        Assert.Equal(HttpStatusCode.Conflict,stale.StatusCode);
        Assert.Equal("application/problem+json",stale.Content.Headers.ContentType!.MediaType);
        var deactivate = await client.PatchAsJsonAsync("/gestao/clientes/" + dto.Id + "/status",new StatusCadastroDto(false,edited.VersaoEdicao));
        Assert.Equal(HttpStatusCode.OK,deactivate.StatusCode);
        var inactive = (await deactivate.Content.ReadFromJsonAsync<CadastroClienteDto>())!;
        Assert.False(inactive.Ativo);
        Assert.True(await database.CadastrosClientes.AnyAsync(c => c.Id == dto.Id));
        var active = await client.PatchAsJsonAsync("/gestao/clientes/" + dto.Id + "/status",new StatusCadastroDto(true,inactive.VersaoEdicao));
        Assert.True((await active.Content.ReadFromJsonAsync<CadastroClienteDto>())!.Ativo);
        Assert.Equal(academicBefore,await Snapshot());
        Assert.Equal(HttpStatusCode.MethodNotAllowed,(await client.DeleteAsync("/gestao/clientes/" + dto.Id)).StatusCode);
    }

    [Fact]
    public async Task Lista_filtra_nome_unidade_status_e_pagina()
    {
        await Criar("Alfa comercial");
        var beta = await Criar("Beta","unidade-b");
        await client.PatchAsJsonAsync("/gestao/clientes/" + beta.Id + "/status",new StatusCadastroDto(false,beta.VersaoEdicao));
        var result = (await client.GetFromJsonAsync<PaginaCadastros>("/gestao/clientes?nome=ALFA&tenantId=unidade-a&ativo=true&tamanhoPagina=1"))!;
        Assert.Equal(1,result.Total);
        Assert.Equal("Alfa comercial",Assert.Single(result.Itens).Nome);
        Assert.Empty((await client.GetFromJsonAsync<PaginaCadastros>("/gestao/clientes?pagina=2&tamanhoPagina=100"))!.Itens);
        Assert.Single((await client.GetFromJsonAsync<PaginaCadastros>("/gestao/clientes?ativo=false"))!.Itens);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/gestao/clientes?pagina=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/gestao/clientes?tamanhoPagina=101")).StatusCode);
    }

    [Theory]
    [InlineData("", "unidade-a", null)]
    [InlineData("Nome", "inexistente", null)]
    [InlineData("Nome", "unidade-a", "email-invalido")]
    public async Task Cadastro_invalido_retorna_400(string nome,string unidade,string? email)
    {
        var response = await client.PostAsJsonAsync("/gestao/clientes",new CriarCadastroDto(nome,unidade,email));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);
    }

    [Fact]
    public async Task Campos_desconhecidos_ids_invalidos_e_status_ausente_sao_rejeitados()
    {
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/gestao/clientes",new { nome="Cliente",tenantId="unidade-a",ativo=false })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.GetAsync("/gestao/clientes/nao-guid")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await client.GetAsync("/gestao/clientes/" + Guid.NewGuid())).StatusCode);
        var dto = await Criar();
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync("/gestao/clientes/" + dto.Id + "/status",new { versaoEdicao=dto.VersaoEdicao })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PatchAsJsonAsync("/gestao/clientes/" + dto.Id + "/status",new StatusCadastroDto(false,Guid.Empty))).StatusCode);
    }

    [Fact]
    public async Task Vinculo_historico_completo_valido_e_duplicado()
    {
        var input = new CriarCadastroDto("Nome","unidade-a",Historico:new(version,"unidade-a","cliente-a"));
        var response = await client.PostAsJsonAsync("/gestao/clientes",input);
        Assert.Equal(HttpStatusCode.Created,response.StatusCode);
        Assert.Equal(input.Historico,(await response.Content.ReadFromJsonAsync<CadastroClienteDto>())!.Historico);
        Assert.Equal(HttpStatusCode.Conflict,(await client.PostAsJsonAsync("/gestao/clientes",input)).StatusCode);
        database.ChangeTracker.Clear();
        Assert.Equal(HttpStatusCode.BadRequest,(await client.PostAsJsonAsync("/gestao/clientes",
            input with { Historico = new(version,"unidade-a","inexistente") })).StatusCode);
    }

    [Fact]
    public async Task Autenticacao_assinatura_expiracao_perfil_e_unidades()
    {
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Login("Consulta");
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Login(units:[]);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Login(expired:true);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Login(signingKey:RandomNumberGenerator.GetBytes(32));
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/gestao/clientes")).StatusCode);
        Login();
        var dto = await Criar();
        Login(units:["unidade-b"]);
        Assert.Empty((await client.GetFromJsonAsync<PaginaCadastros>("/gestao/clientes"))!.Itens);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/gestao/clientes/" + dto.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/gestao/clientes?tenantId=unidade-a")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PostAsJsonAsync("/gestao/clientes",new CriarCadastroDto("Nome","unidade-a"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync("/gestao/clientes/" + dto.Id,new EditarCadastroDto(dto.VersaoEdicao,"Nome","unidade-b"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PatchAsJsonAsync("/gestao/clientes/" + dto.Id + "/status",new StatusCadastroDto(false,dto.VersaoEdicao))).StatusCode);
    }

    [Fact]
    public async Task Http_sem_tls_e_bloqueado_e_health_preservado()
    {
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("http://localhost/gestao/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/unidades")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/clientes")).StatusCode);
    }

    [Fact]
    public async Task Cors_autoriza_apenas_origem_local_exata()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options,"/gestao/clientes");
        request.Headers.Add("Origin","http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method","POST");
        request.Headers.Add("Access-Control-Request-Headers","authorization,content-type");
        var response = await client.SendAsync(request);
        Assert.Equal("http://localhost:5173",Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        using var bad = new HttpRequestMessage(HttpMethod.Options,"/gestao/clientes");
        bad.Headers.Add("Origin","https://nao-autorizado.example");
        bad.Headers.Add("Access-Control-Request-Method","POST");
        Assert.False((await client.SendAsync(bad)).Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("GET","/gestao/clientes")]
    [InlineData("GET","/gestao/clientes/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST","/gestao/clientes")]
    [InlineData("PUT","/gestao/clientes/00000000-0000-0000-0000-000000000001")]
    [InlineData("PATCH","/gestao/clientes/00000000-0000-0000-0000-000000000001/status")]
    public async Task Todos_endpoints_exigem_autenticacao(string method,string path)
    {
        client.DefaultRequestHeaders.Authorization = null;
        using var request = new HttpRequestMessage(new HttpMethod(method),path);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Unauthorized,response.StatusCode);
        Assert.Equal("application/problem+json",response.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task Transferencia_exige_unidade_destino_e_preserva_sigilo_do_historico()
    {
        var dto = await Criar();
        Login(units:["unidade-a"]);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.PutAsJsonAsync("/gestao/clientes/" + dto.Id,
            new EditarCadastroDto(dto.VersaoEdicao,"Transferido","unidade-b"))).StatusCode);
        Login();
        var response = await client.PostAsJsonAsync("/gestao/clientes",
            new CriarCadastroDto("Vinculado","unidade-a",Historico:new(version,"unidade-a","cliente-a")));
        var vinculado = (await response.Content.ReadFromJsonAsync<CadastroClienteDto>())!;
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync("/gestao/clientes/" + vinculado.Id,
            new EditarCadastroDto(vinculado.VersaoEdicao,"Vinculado","unidade-b"))).StatusCode);
        Login(units:["unidade-b"]);
        Assert.Empty((await client.GetFromJsonAsync<PaginaCadastros>("/gestao/clientes"))!.Itens);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/gestao/clientes/" + vinculado.Id)).StatusCode);
    }
    private Task<string> Snapshot() => database.Database.SqlQueryRaw<string>("""
        SELECT coalesce(jsonb_agg(d ORDER BY d::text)::text,'[]') AS "Value" FROM (
        SELECT to_jsonb(t) AS d FROM clientes t
        UNION ALL SELECT to_jsonb(t) FROM eventos_cliente t
        UNION ALL SELECT to_jsonb(t) FROM historico_saude_cliente t
        UNION ALL SELECT to_jsonb(t) FROM indicadores_unidade t
        UNION ALL SELECT to_jsonb(t) FROM unidades t
        UNION ALL SELECT to_jsonb(t) FROM serie_engajamento_unidade t
        UNION ALL SELECT to_jsonb(t) FROM serie_funil_unidade t
        UNION ALL SELECT to_jsonb(t) FROM fatores_risco_unidade t
        UNION ALL SELECT to_jsonb(t) FROM versoes_dataset t) s
        """).SingleAsync();
}

public sealed class GestaoDesabilitadaTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Inicializacao_bloqueia_destino_externo_ou_chave_ausente(bool externo)
    {
        await using var root = new PrimoraApiFactory();
        await using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_,config) =>
            config.AddInMemoryCollection(new Dictionary<string,string?>
            {
                ["Gestao:Habilitada"]="true",
                ["Gestao:SigningKey"]=externo ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) : null,
                ["ConnectionStrings:Primora"]=externo
                    ? "Host=192.0.2.1;Port=5433;Database=primora_gestao_demo;Username=unused"
                    : "Host=127.0.0.1;Port=5433;Database=primora_gestao_demo;Username=unused"
            })));
        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("Development",false)]
    [InlineData("Production",false)]
    [InlineData("Production",true)]
    public async Task Rotas_desabilitadas_inclusive_flag_em_producao(string environment,bool flag)
    {
        await using var root = new PrimoraApiFactory(environment:environment);
        await using var factory = root.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_,config) =>
            config.AddInMemoryCollection(new Dictionary<string,string?>
            { ["Gestao:Habilitada"]=flag.ToString(),["Hosting:TlsTerminatedByProxy"]="true" })));
        using var client = factory.CreateClient(new() { BaseAddress=new Uri("https://localhost") });
        foreach (var method in new[] { HttpMethod.Get,HttpMethod.Post,HttpMethod.Put,HttpMethod.Patch })
        {
            using var request = new HttpRequestMessage(method,"/gestao/clientes");
            Assert.Equal(HttpStatusCode.NotFound,(await client.SendAsync(request)).StatusCode);
        }
    }
}

