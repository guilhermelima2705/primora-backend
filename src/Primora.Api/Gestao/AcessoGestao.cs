using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Primora.Infrastructure.Persistence;

namespace Primora.Api.Gestao;

public static class AcessoGestao
{
    public const string Esquema = "GestaoBearer";
    public const string Politica = "GestaoAdministrativa";
    public const string Consulta = "GestaoConsulta";
    public static bool Habilitado(IConfiguration configuration, IHostEnvironment environment) =>
        configuration.GetValue<bool>("Gestao:Habilitada") &&
        (environment.IsDevelopment() || Nuvem(configuration, environment));
    public static bool Nuvem(IConfiguration configuration, IHostEnvironment environment) =>
        environment.IsProduction() && configuration.GetValue<bool>("Gestao:Nuvem:Habilitada");
    public static string Emissor(IConfiguration c) => c.GetValue<bool>("Gestao:Nuvem:Habilitada") ? "primora-gestao-nuvem" : "primora-gestao-local";

    public static void AplicarHttpsDoProxy(HttpContext context, IConfiguration configuration, IHostEnvironment environment)
    {
        // Somente o modo nuvem explicitamente hospedado atrás do proxy TLS gerenciado.
        // O Render não expõe a porta HTTP interna diretamente à internet.
        if (Nuvem(configuration, environment) && configuration.GetValue<bool>("Hosting:TlsTerminatedByProxy") &&
            context.Request.Headers["X-Forwarded-Proto"].ToString() == "https")
            context.Request.Scheme = "https";
    }

    public static IServiceCollection AddAcessoGestao(this IServiceCollection services)
    {
        services.AddAuthentication().AddJwtBearer(Esquema, _ => { });
        services.AddOptions<JwtBearerOptions>(Esquema).Configure<IConfiguration>((options, configuration) =>
        {
            options.MapInboundClaims = false;
            options.RequireHttpsMetadata = true;
            options.IncludeErrorDetails = false;
            var chave = configuration["Gestao:SigningKey"];
            options.TokenValidationParameters = new()
            {
                ValidateIssuer = true, ValidIssuer = Emissor(configuration),
                ValidateAudience = true, ValidAudience = "primora-gestao-demo",
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = string.IsNullOrEmpty(chave) ? null : new SymmetricSecurityKey(Convert.FromBase64String(chave)),
                ValidateLifetime = true, RequireExpirationTime = true,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.FromSeconds(15), RoleClaimType = "role", NameClaimType = "sub"
            };
        });
        services.AddAuthorization(options => options.AddPolicy(Politica, policy =>
            policy.AddAuthenticationSchemes(Esquema).RequireAuthenticatedUser()
                .RequireRole("Administrador").RequireAssertion(context =>
                    context.User.FindAll("unidade").Any(claim => !string.IsNullOrWhiteSpace(claim.Value)))));
        services.AddAuthorization(options => options.AddPolicy(Consulta, policy =>
            policy.AddAuthenticationSchemes(Esquema).RequireAuthenticatedUser()
                .RequireRole("Administrador", "Consulta").RequireAssertion(context =>
                    context.User.FindAll("unidade").Any(claim => !string.IsNullOrWhiteSpace(claim.Value)))));
        services.AddScoped<LoginDemonstracao>();
        return services;
    }

    public static void ValidarConfiguracao(WebApplication app)
    {
        if (!Habilitado(app.Configuration, app.Environment)) return;
        BancoDemonstracao.Validar(app.Configuration.GetConnectionString("Primora"), app.Configuration);
        if (!Nuvem(app.Configuration, app.Environment)) LoginDemonstracao.ValidarConfiguracao(app.Configuration);
        var chave = app.Configuration["Gestao:SigningKey"];
        if (string.IsNullOrWhiteSpace(chave) || Convert.FromBase64String(chave).Length < 32)
            throw new InvalidOperationException("Configure uma chave local de demonstração com pelo menos 256 bits.");
    }
}

