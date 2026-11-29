using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Primora.Application.Gestao;

public sealed class ConsultaCadastros
{
    [StringLength(200)] public string? Nome { get; init; }
    [StringLength(200)] public string? TenantId { get; init; }
    public bool? Ativo { get; init; }
    [Range(1, int.MaxValue)] public int Pagina { get; init; } = 1;
    [Range(1, 100)] public int TamanhoPagina { get; init; } = 20;
}

public sealed record VinculoHistoricoDto(Guid VersaoId, [Required] string TenantId, [Required] string ClienteId);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CriarCadastroDto(
    [Required, StringLength(200)] string Nome,
    [Required, StringLength(200)] string TenantId,
    [EmailAddress, StringLength(254)] string? Email = null,
    [StringLength(30)] string? Telefone = null,
    VinculoHistoricoDto? Historico = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EditarCadastroDto(
    Guid VersaoEdicao,
    [Required, StringLength(200)] string Nome,
    [Required, StringLength(200)] string TenantId,
    [EmailAddress, StringLength(254)] string? Email = null,
    [StringLength(30)] string? Telefone = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StatusCadastroDto([Required] bool? Ativo, Guid VersaoEdicao);

public sealed record CadastroClienteDto(Guid Id, string Nome, string TenantId, string TenantNome,
    string? Email, string? Telefone, bool Ativo, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm,
    Guid VersaoEdicao, VinculoHistoricoDto? Historico);

public sealed record PaginaCadastros(IReadOnlyList<CadastroClienteDto> Itens, int Total, int Pagina, int TamanhoPagina);

