using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Primora.Application.Autenticacao;

namespace Primora.Api.Gestao;

public sealed class LoginDemonstracao(IConfiguration configuration)
{
    public static void ValidarConfiguracao(IConfiguration configuration)
    {
        var usuario = configuration["Gestao:Login:Usuario"];
        var unidades = Unidades(configuration);
        if (string.IsNullOrWhiteSpace(usuario) || usuario.Length > 100 ||
            !SenhaDemonstracao.FormatoValido(configuration["Gestao:Login:SenhaHash"]) ||
            unidades.Length == 0 || unidades.Any(u => !new[] { "vetor-sul", "vetor-centro-oeste", "vetor-norte", "vetor-litoral" }.Contains(u)))
            throw new InvalidOperationException("Configure o administrador local com Set-PrimoraGestaoLogin.ps1.");
    }

    public LoginResposta? Autenticar(string usuario, string senha)
    {
        var configurado = configuration["Gestao:Login:Usuario"]!;
        // Derivar a senha também para usuário inexistente, sem revelar qual campo falhou.
        var senhaValida = SenhaDemonstracao.Verificar(senha, configuration["Gestao:Login:SenhaHash"]!);
        if (!senhaValida || !string.Equals(usuario, configurado, StringComparison.Ordinal)) return null;
        var agora = DateTime.UtcNow;
        var expira = agora.AddHours(1);
        var unidades = Unidades(configuration);
        var claims = new List<Claim>
        {
            new("sub",configurado), new("role","Administrador"), new("jti",Guid.NewGuid().ToString())
        };
        claims.AddRange(unidades.Select(unidade => new Claim("unidade",unidade)));
        var jwt = new JwtSecurityToken("primora-gestao-local","primora-gestao-demo",claims,agora,expira,
            new SigningCredentials(new SymmetricSecurityKey(Convert.FromBase64String(configuration["Gestao:SigningKey"]!)),SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(jwt),"Bearer",expira,
            new(configurado,"Administrador",unidades));
    }

    private static string[] Unidades(IConfiguration configuration) =>
        (configuration["Gestao:Login:Unidades"] ?? "").Split(',',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
}

public sealed record UsuarioSessao(string Nome, string Perfil, IReadOnlyList<string> Unidades);
public sealed record LoginResposta(string AccessToken, string TokenType, DateTime ExpiraEm, UsuarioSessao Usuario);

