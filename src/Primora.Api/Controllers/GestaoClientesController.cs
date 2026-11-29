using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Primora.Api.Gestao;
using Primora.Application.Gestao;

namespace Primora.Api.Controllers;

[ApiController]
[Route("gestao/clientes")]
[Authorize(Policy = AcessoGestao.Politica)]
public sealed class GestaoClientesController(IGestaoClientes servico) : ControllerBase
{
    private string[] Unidades => User.FindAll("unidade").Select(c => c.Value).Where(v => !string.IsNullOrWhiteSpace(v)).Distinct().ToArray();

    [HttpGet]
    public Task<PaginaCadastros> Listar([FromQuery] ConsultaCadastros consulta, CancellationToken ct) =>
        servico.ListarAsync(consulta, Unidades, ct);

    [HttpGet("{id}")]
    public Task<CadastroClienteDto> Buscar(Guid id, CancellationToken ct) => servico.BuscarAsync(id, Unidades, ct);

    [HttpPost]
    public async Task<ActionResult<CadastroClienteDto>> Criar(CriarCadastroDto entrada, CancellationToken ct)
    {
        var resultado = await servico.CriarAsync(entrada, Unidades, ct);
        return CreatedAtAction(nameof(Buscar), new { id = resultado.Id }, resultado);
    }

    [HttpPut("{id}")]
    public Task<CadastroClienteDto> Editar(Guid id, EditarCadastroDto entrada, CancellationToken ct) =>
        servico.EditarAsync(id, entrada, Unidades, ct);

    [HttpPatch("{id}/status")]
    public Task<CadastroClienteDto> Status(Guid id, StatusCadastroDto entrada, CancellationToken ct) =>
        servico.AlterarStatusAsync(id, entrada, Unidades, ct);
}

