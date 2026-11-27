using Microsoft.AspNetCore.Mvc;
using SandeExam.Api.Data.Repositories;

namespace SandeExam.Api.Controllers;

[ApiController]
[Route("api/marcas")]
public class MarcasController : ControllerBase
{
    private readonly MarcaRepository _repo;
    public MarcasController(MarcaRepository repo) => _repo = repo;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? q, [FromQuery] int? idEntidad)
    {
        var result = await _repo.BuscarAsync(q, idEntidad);
        return Ok(result);
    }
}
