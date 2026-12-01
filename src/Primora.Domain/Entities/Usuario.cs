namespace Primora.Domain.Entities;
public sealed class Usuario
{
    private Usuario() { }
    public Usuario(string nome, string senhaHash)
    {
        Nome = Validacao.Texto(nome, nameof(nome)).Trim();
        if (Nome.Length > 100) throw new ArgumentException("Usuário deve ter até 100 caracteres.");
        NomeNormalizado = Nome.ToUpperInvariant();
        SenhaHash = Validacao.Texto(senhaHash, nameof(senhaHash));
        Id = Guid.NewGuid();
        CriadoEm = DateTimeOffset.UtcNow;
    }
    public Guid Id { get; private set; }
    public string Nome { get; private set; } = "";
    public string NomeNormalizado { get; private set; } = "";
    public string SenhaHash { get; private set; } = "";
    public string Perfil { get; private set; } = "Administrador";
    public bool Ativo { get; private set; } = true;
    public DateTimeOffset CriadoEm { get; private set; }
    public ICollection<UsuarioUnidade> Unidades { get; private set; } = new List<UsuarioUnidade>();
}
public sealed class UsuarioUnidade
{
    private UsuarioUnidade() { }
    public UsuarioUnidade(Guid usuarioId, Guid versaoId, string unidadeId)
    {
        UsuarioId = Validacao.Identificador(usuarioId, nameof(usuarioId));
        VersaoId = Validacao.Identificador(versaoId, nameof(versaoId));
        UnidadeId = Validacao.Texto(unidadeId, nameof(unidadeId));
    }
    public Guid UsuarioId { get; private set; }
    public Guid VersaoId { get; private set; }
    public string UnidadeId { get; private set; } = "";
    public Usuario Usuario { get; private set; } = null!;
    public Unidade Unidade { get; private set; } = null!;
}
