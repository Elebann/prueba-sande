using Microsoft.AspNetCore.Mvc;
using SandeExam.Api.Data.Repositories;

namespace SandeExam.Api.Controllers;

[ApiController]
[Route("api/proveedores")]
public class ProveedoresController : ControllerBase
{
    private readonly ProveedorRepository _repo;
    public ProveedoresController(ProveedorRepository repo) => _repo = repo;

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? q)
    {
        var result = await _repo.BuscarAsync(q);
        return Ok(result);
    }
}
