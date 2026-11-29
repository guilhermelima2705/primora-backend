using System.Net.Mail;

namespace Primora.Domain.Entities;

public sealed class CadastroCliente
{
    private CadastroCliente() { }

    public CadastroCliente(Guid unidadeVersaoId, string unidadeId, string nome,
        string? email = null, string? telefone = null, Cliente? historico = null)
    {
        UnidadeVersaoId = Validacao.Identificador(unidadeVersaoId, nameof(unidadeVersaoId));
        UnidadeId = Validacao.Texto(unidadeId, nameof(unidadeId));
        if (historico is not null)
        {
            if (historico.VersaoId != unidadeVersaoId || historico.UnidadeId != unidadeId)
                throw new ArgumentException("O vínculo inicial deve corresponder à unidade do cliente histórico.", nameof(historico));
            HistoricoVersaoId = historico.VersaoId;
            HistoricoUnidadeId = historico.UnidadeId;
            HistoricoClienteId = historico.Id;
        }
        Id = Guid.NewGuid();
        AtualizarDados(unidadeVersaoId, unidadeId, nome, email, telefone);
        Ativo = true;
        CriadoEm = AtualizadoEm;
    }

    public Guid Id { get; private set; }
    public Guid UnidadeVersaoId { get; private set; }
    public string UnidadeId { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public string? Telefone { get; private set; }
    public bool Ativo { get; private set; } = true;
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }
    public Guid VersaoEdicao { get; private set; }
    public Guid? HistoricoVersaoId { get; private set; }
    public string? HistoricoUnidadeId { get; private set; }
    public string? HistoricoClienteId { get; private set; }
    public Unidade Unidade { get; private set; } = null!;
    public Cliente? ClienteHistorico { get; private set; }

    public void AtualizarDados(Guid unidadeVersaoId, string unidadeId, string nome,
        string? email = null, string? telefone = null)
    {
        var novaVersao = Validacao.Identificador(unidadeVersaoId, nameof(unidadeVersaoId));
        var novaUnidade = Validacao.Texto(unidadeId, nameof(unidadeId));
        var novoNome = Validacao.Texto(nome, nameof(nome)).Trim();
        if (novoNome.Length > 200) throw new ArgumentException("Nome deve ter até 200 caracteres.", nameof(nome));
        var novoEmail = Opcional(email, 254, nameof(email));
        if (novoEmail is not null && (!MailAddress.TryCreate(novoEmail, out var endereco) || endereco.Address != novoEmail))
            throw new ArgumentException("E-mail inválido.", nameof(email));
        var novoTelefone = Opcional(telefone, 30, nameof(telefone));

        UnidadeVersaoId = novaVersao;
        UnidadeId = novaUnidade;
        Nome = novoNome;
        Email = novoEmail;
        Telefone = novoTelefone;
        RegistrarAlteracao();
    }

    public void Desativar() => DefinirStatus(false);

    public void DefinirStatus(bool ativo)
    {
        if (Ativo == ativo) return;
        Ativo = ativo;
        RegistrarAlteracao();
    }

    private void RegistrarAlteracao()
    {
        AtualizadoEm = DateTimeOffset.UtcNow;
        VersaoEdicao = Guid.NewGuid();
    }

    private static string? Opcional(string? valor, int limite, string campo)
    {
        var texto = valor?.Trim();
        if (string.IsNullOrEmpty(texto)) return null;
        if (texto.Length > limite) throw new ArgumentException($"O campo deve ter até {limite} caracteres.", campo);
        return texto;
    }
}
