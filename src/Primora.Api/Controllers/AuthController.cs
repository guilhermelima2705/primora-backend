using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Primora.Api.Gestao;

namespace Primora.Api.Controllers;

[ApiController]
[Route("auth")]
public sealed class AuthController(LoginDemonstracao login) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("LoginDemonstracao")]
    public async Task<ActionResult<LoginResposta>> Entrar(LoginEntrada entrada, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";
        var resposta = await login.AutenticarAsync(entrada.Usuario.Trim(),entrada.Senha, ct);
        if (resposta is null) return Problem(statusCode:401,title:"Usuário ou senha inválidos.");
        return Ok(resposta);
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LoginEntrada([Required,StringLength(100)] string Usuario,
    [Required,StringLength(256)] string Senha);

