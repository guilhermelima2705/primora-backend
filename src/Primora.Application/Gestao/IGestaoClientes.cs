namespace Primora.Application.Gestao;

public interface IGestaoClientes
{
    Task<PaginaCadastros> ListarAsync(ConsultaCadastros consulta, IReadOnlyCollection<string> unidades, CancellationToken cancellationToken);
    Task<CadastroClienteDto> BuscarAsync(Guid id, IReadOnlyCollection<string> unidades, CancellationToken cancellationToken);
    Task<CadastroClienteDto> CriarAsync(CriarCadastroDto entrada, IReadOnlyCollection<string> unidades, CancellationToken cancellationToken);
    Task<CadastroClienteDto> EditarAsync(Guid id, EditarCadastroDto entrada, IReadOnlyCollection<string> unidades, CancellationToken cancellationToken);
    Task<CadastroClienteDto> AlterarStatusAsync(Guid id, StatusCadastroDto entrada, IReadOnlyCollection<string> unidades, CancellationToken cancellationToken);
}

