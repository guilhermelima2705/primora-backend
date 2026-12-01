using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Primora.Infrastructure.Persistence;
using Primora.Api.Gestao;
using Primora.Api.Controllers;
using Primora.Api.ErrorHandling;
using Primora.Application;
using Primora.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddAcessoGestao();
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("LoginDemonstracao", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "loopback",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await Results.Problem(statusCode:429,title:"Muitas tentativas. Aguarde um minuto e tente novamente.")
            .ExecuteAsync(context.HttpContext);
    };
});
builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    var frontendOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (frontendOrigins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
        uri.Scheme is not ("https" or "http") || origin != uri.GetLeftPart(UriPartial.Authority)))
        throw new InvalidOperationException("Configure Cors:AllowedOrigins com origens HTTP(S) exatas.");

    options.AddDefaultPolicy(policy => policy.WithOrigins(frontendOrigins)
        .WithMethods(AcessoGestao.Habilitado(builder.Configuration, builder.Environment)
            ? [HttpMethods.Get, HttpMethods.Post, HttpMethods.Put, HttpMethods.Patch, HttpMethods.Options]
            : [HttpMethods.Get])
        .WithHeaders("Authorization", "Content-Type")
        .WithExposedHeaders(DatasetController.GeradoEmHeader));
});
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
        context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddDbContext<PrimoraDbContext>((provider, options) =>
{
    if (AcessoGestao.Habilitado(provider.GetRequiredService<IConfiguration>(),
        provider.GetRequiredService<IHostEnvironment>()))
        options.AddInterceptors(new ConexaoDemonstracaoInterceptor(provider.GetRequiredService<IConfiguration>()));
});

var app = builder.Build();
AcessoGestao.ValidarConfiguracao(app);
app.UseExceptionHandler();
app.UseStatusCodePages();
// O proxy gerenciado termina o TLS e redireciona o HTTP público.
if (!app.Environment.IsDevelopment() &&
    !app.Configuration.GetValue<bool>("Hosting:TlsTerminatedByProxy"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.Use(async (context, next) =>
{
    AcessoGestao.AplicarHttpsDoProxy(context, app.Configuration, app.Environment);
    if (context.Request.Path.StartsWithSegments("/gestao") || context.Request.Path.StartsWithSegments("/auth") ||
        (AcessoGestao.Habilitado(app.Configuration, app.Environment) && context.Request.Path != "/health"))
    {
        if (!AcessoGestao.Habilitado(app.Configuration, app.Environment))
        {
            context.Response.StatusCode = 404;
            return;
        }
        var remoto = context.Connection.RemoteIpAddress;
        var nuvem = AcessoGestao.Nuvem(app.Configuration, app.Environment);
        var https = context.Request.IsHttps || (nuvem && app.Configuration.GetValue<bool>("Hosting:TlsTerminatedByProxy") &&
            context.Request.Headers["X-Forwarded-Proto"].ToString() == "https");
        if (!https || (!nuvem && remoto is not null && !System.Net.IPAddress.IsLoopback(remoto)))
        {
            await Results.Problem(statusCode: 403, title: "A gestão requer HTTPS e acesso local.").ExecuteAsync(context);
            return;
        }
    }
    await next();
});
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (AcessoGestao.Habilitado(app.Configuration, app.Environment) &&
        !context.Request.Path.Equals("/health") && !context.Request.Path.Equals("/auth/login"))
    {
        var autenticado = await context.AuthenticateAsync(AcessoGestao.Esquema);
        if (!autenticado.Succeeded)
        {
            await context.ChallengeAsync(AcessoGestao.Esquema);
            return;
        }
        context.User = autenticado.Principal!;
        var autorizado = await context.RequestServices.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(context.User, null, AcessoGestao.Consulta);
        if (!autorizado.Succeeded)
        {
            await context.ForbidAsync(AcessoGestao.Esquema);
            return;
        }
    }
    await next();
});
app.UseAuthorization();
app.MapControllers();
app.Run();

public partial class Program;
