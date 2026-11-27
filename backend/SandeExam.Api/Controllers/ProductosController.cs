using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using SandeExam.Api.Data.Repositories;
using SandeExam.Api.Models.Requests;
using SandeExam.Api.Models.Responses;

namespace SandeExam.Api.Controllers;

[ApiController]
[Route("api/productos")]
public class ProductosController : ControllerBase
{
    private readonly ProductoRepository _repo;
    public ProductosController(ProductoRepository repo) => _repo = repo;

    [HttpGet("consulta")]
    public async Task<IActionResult> Consulta(
        [FromQuery] int idEntidad,
        [FromQuery] string? marca,
        [FromQuery] int minClientes = 0,
        [FromQuery] string? tipos = null,
        [FromQuery] string? situaciones = null)
    {
        var result = await _repo.ConsultarAsync(idEntidad, marca, minClientes, tipos, situaciones);
        return Ok(result);
    }

    [HttpGet("principales/buscar")]
    public async Task<IActionResult> BuscarPrincipales(
        [FromQuery] string? q,
        [FromQuery] int? excluirId,
        [FromQuery] int? idEntidadOrigen)
    {
        var result = await _repo.BuscarPrincipalesAsync(q, excluirId, idEntidadOrigen);
        return Ok(result);
    }

    [HttpPost("unificar")]
    public async Task<IActionResult> Unificar([FromBody] UnificarRequest request)
    {
        try
        {
            var result = await _repo.UnificarAsync(request);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (SqlException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message }); //500 en caso de error https://http.cat/status/500
        }
    }
}

