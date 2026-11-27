using Microsoft.Data.SqlClient;
using SandeExam.Api.Data;
using SandeExam.Api.Models.Dtos;

namespace SandeExam.Api.Data.Repositories;

public class ProveedorRepository
{
    private readonly SqlConnectionFactory _factory;
    public ProveedorRepository(SqlConnectionFactory factory) => _factory = factory;

    public async Task<List<ProveedorDto>> BuscarAsync(string? q)
    {
        var result = new List<ProveedorDto>();
        var pattern = string.IsNullOrWhiteSpace(q) ? "%" : "%" + q.Trim() + "%";
        
        using var conn = _factory.Create();
        
        await conn.OpenAsync();
        
        using var cmd = new SqlCommand(@"
            SELECT id_entidad, Gana_rut, abreviacion, razon_social
            FROM entidad
            WHERE Tipo = 1 AND gana_secuencia = '001'
              AND (abreviacion LIKE @q OR razon_social LIKE @q)
            ORDER BY abreviacion", conn);
        cmd.Parameters.AddWithValue("@q", pattern);
        
        using var r = await cmd.ExecuteReaderAsync();
        
        while (await r.ReadAsync())
        {
            result.Add(new ProveedorDto
            {
                IdEntidad = r.GetInt32(0),
                Rut = r.IsDBNull(1) ? "" : r.GetString(1).Trim(),
                Abreviacion = r.IsDBNull(2) ? "" : r.GetString(2).Trim(),
                RazonSocial = r.IsDBNull(3) ? "" : r.GetString(3).Trim()
            });
        }
        
        return result;
    }
}

