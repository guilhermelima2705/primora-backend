using System.IdentityModel.Tokens.Jwt;
using Microsoft.EntityFrameworkCore;
using Primora.Infrastructure.Persistence;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Primora.Application.Autenticacao;

namespace Primora.Api.Gestao;

public sealed class LoginDemonstracao(IConfiguration configuration, PrimoraDbContext database, IHostEnvironment environment)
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

    public async Task<LoginResposta?> AutenticarAsync(string usuario, string senha, CancellationToken ct = default)
    {
        if (AcessoGestao.Nuvem(configuration, environment))
        {
            database.ValidarDestinoDemonstracao();
            var normalizado = usuario.ToUpperInvariant();
            var conta = await database.Usuarios.AsNoTracking().Include(x => x.Unidades)
                .SingleOrDefaultAsync(x => x.NomeNormalizado == normalizado, ct);
            var valida = SenhaDemonstracao.Verificar(senha, conta?.SenhaHash ?? HashInexistente);
            if (!valida || conta is null || !conta.Ativo || conta.Perfil != "Administrador") return null;
            var publicado = await database.VersoesDataset.AsNoTracking()
                .Where(x => x.HashSha256 == configuration["DatasetPublicacao:HashSha256"])
                .Select(x => x.Id).SingleAsync(ct);
            var unidades = conta.Unidades.Where(x => x.VersaoId == publicado).Select(x => x.UnidadeId).ToArray();
            return unidades.Length == 0 ? null : Emitir(conta.Nome, conta.Id.ToString(), unidades);
        }
        return Autenticar(usuario, senha);
    }
    private static readonly string HashInexistente = SenhaDemonstracao.CriarHash(Guid.NewGuid().ToString("N"));
    public LoginResposta? Autenticar(string usuario, string senha)
    {
        var configurado = configuration["Gestao:Login:Usuario"]!;
        // Derivar a senha também para usuário inexistente, sem revelar qual campo falhou.
        var senhaValida = SenhaDemonstracao.Verificar(senha, configuration["Gestao:Login:SenhaHash"]!);
        if (!senhaValida || !string.Equals(usuario, configurado, StringComparison.Ordinal)) return null;
        return Emitir(configurado, configurado, Unidades(configuration));
    }
    private LoginResposta Emitir(string configurado, string identificador, string[] unidades)
    {
        var agora = DateTime.UtcNow;
        var expira = agora.AddHours(1);
        
        var claims = new List<Claim>
        {
            new("sub",identificador), new("role","Administrador"), new("jti",Guid.NewGuid().ToString())
        };
        claims.AddRange(unidades.Select(unidade => new Claim("unidade",unidade)));
        var jwt = new JwtSecurityToken(AcessoGestao.Emissor(configuration),"primora-gestao-demo",claims,agora,expira,
            new SigningCredentials(new SymmetricSecurityKey(Convert.FromBase64String(configuration["Gestao:SigningKey"]!)),SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(jwt),"Bearer",expira,
            new(configurado,"Administrador",unidades));
    }

    private static string[] Unidades(IConfiguration configuration) =>
        (configuration["Gestao:Login:Unidades"] ?? "").Split(',',StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().ToArray();
}

public sealed record UsuarioSessao(string Nome, string Perfil, IReadOnlyList<string> Unidades);
public sealed record LoginResposta(string AccessToken, string TokenType, DateTime ExpiraEm, UsuarioSessao Usuario);

