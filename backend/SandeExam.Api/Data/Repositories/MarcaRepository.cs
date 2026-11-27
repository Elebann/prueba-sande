using Microsoft.Data.SqlClient;
using SandeExam.Api.Data;
using SandeExam.Api.Models.Dtos;

namespace SandeExam.Api.Data.Repositories;

public class MarcaRepository
{
    private readonly SqlConnectionFactory _factory;
    public MarcaRepository(SqlConnectionFactory factory) => _factory = factory;

    public async Task<List<MarcaDto>> BuscarAsync(string? q, int? idEntidad)
    {
        var result = new List<MarcaDto>();
        var pattern = string.IsNullOrWhiteSpace(q) ? "%" : "%" + q.Trim() + "%";

        string sql;
        if (idEntidad.HasValue)
        {
            sql = @"
                SELECT DISTINCT m.MAR_Codigo, m.MAR_Descripcion
                FROM marcas m
                INNER JOIN tfc_vista_maestro_productos v ON v.id_marca = m.MAR_Codigo
                WHERE v.id_entidad = @idEntidad
                  AND m.MAR_Descripcion LIKE @q
                ORDER BY m.MAR_Descripcion";
        }
        else
        {
            sql = @"
                SELECT MAR_Codigo, MAR_Descripcion
                FROM marcas
                WHERE MAR_Descripcion LIKE @q
                ORDER BY MAR_Descripcion";
        }

        using var conn = _factory.Create();
        
        await conn.OpenAsync();

        using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@q", pattern);
        
        if (idEntidad.HasValue) cmd.Parameters.AddWithValue("@idEntidad", idEntidad.Value);
        
        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            result.Add(new MarcaDto
            {
                IdMarca = r.GetInt32(0),
                Marca = r.IsDBNull(1) ? "" : r.GetString(1).Trim()
            });
        }
        
        return result;
    }
}

