using Primora.Api.Gestao;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Primora.Application.Dataset;

namespace Primora.Api.Controllers;

[ApiController]
public sealed class DatasetController(IDatasetConsultas consultas, IConfiguration configuration, IHostEnvironment environment) : ControllerBase
{
    public const string GeradoEmHeader = "X-Dataset-Gerado-Em";

    [HttpGet("/unidades")]
    [ProducesResponseType<IReadOnlyList<UnidadeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<UnidadeDto>>> ListarUnidades(CancellationToken cancellationToken) =>
        Responder(await consultas.ListarUnidadesAsync(cancellationToken));

    [HttpGet("/clientes")]
    [ProducesResponseType<IReadOnlyList<ClienteDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<IReadOnlyList<ClienteDto>>> ListarClientes(CancellationToken cancellationToken) =>
        Responder(await consultas.ListarClientesAsync(cancellationToken));

    private OkObjectResult Responder<T>(ListagemDataset<T> listagem)
    {
        if (listagem.GeradoEm is { } geradoEm)
            Response.Headers[GeradoEmHeader] = geradoEm.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        if (AcessoGestao.Habilitado(configuration, environment))
        {
            var unidades = User.FindAll("unidade").Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
            if (typeof(T) == typeof(UnidadeDto))
                return Ok(listagem.Itens.Cast<UnidadeDto>().Where(item => unidades.Contains(item.Id)).ToArray());
            if (typeof(T) == typeof(ClienteDto))
                return Ok(listagem.Itens.Cast<ClienteDto>().Where(item => unidades.Contains(item.TenantId)).ToArray());
        }
        return Ok(listagem.Itens);
    }
}
