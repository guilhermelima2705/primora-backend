using System.Globalization;
using System.Security.Cryptography;

namespace Primora.Application.Autenticacao;

public static class SenhaDemonstracao
{
    public const int Iteracoes = 600_000;
    public static string CriarHash(string senha)
    {
        if (string.IsNullOrEmpty(senha) || senha.Length is < 12 or > 256)
            throw new ArgumentException("A senha deve ter entre 12 e 256 caracteres.");
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(senha, salt, Iteracoes, HashAlgorithmName.SHA256, 32);
        return string.Join('$', "PBKDF2-SHA256", Iteracoes.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    public static bool FormatoValido(string? valor)
    {
        var partes = valor?.Split('$');
        if (partes is not { Length: 4 } || partes[0] != "PBKDF2-SHA256" || partes[1] != "600000") return false;
        try { return Convert.FromBase64String(partes[2]).Length == 16 && Convert.FromBase64String(partes[3]).Length == 32; }
        catch (FormatException) { return false; }
    }

    public static bool Verificar(string senha, string hash)
    {
        if (!FormatoValido(hash) || senha.Length > 256) return false;
        var partes = hash.Split('$');
        var calculado = Rfc2898DeriveBytes.Pbkdf2(senha, Convert.FromBase64String(partes[2]), Iteracoes, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(calculado, Convert.FromBase64String(partes[3]));
    }
}

