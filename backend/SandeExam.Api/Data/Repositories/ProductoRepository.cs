using System.Data;
using Microsoft.Data.SqlClient;
using SandeExam.Api.Data;
using SandeExam.Api.Models.Dtos;
using SandeExam.Api.Models.Requests;
using SandeExam.Api.Models.Responses;

namespace SandeExam.Api.Data.Repositories;

public class ProductoRepository
{
    private readonly SqlConnectionFactory _factory;
    public ProductoRepository(SqlConnectionFactory factory) => _factory = factory;

    private static List<string> Split(string? csv) =>
        string.IsNullOrWhiteSpace(csv)
            ? new List<string>()
            : csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                 .Where(x => !string.IsNullOrWhiteSpace(x))
                 .Distinct()
                 .ToList();

    private static (string where, List<SqlParameter> parameters) BuildFilters(
        int idEntidad, string? marca, int minClientes, string? tiposCsv, string? situacionesCsv)
    {
        var parameters = new List<SqlParameter>
        {
            new("@idEntidad", idEntidad),
            new("@minClientes", minClientes)
        };
        var where = "WHERE id_entidad = @idEntidad AND ncli >= @minClientes";

        if (!string.IsNullOrWhiteSpace(marca))
        {
            where += " AND marca = @marca";
            parameters.Add(new("@marca", marca.Trim()));
        }

        var tipos = Split(tiposCsv);
        if (tipos.Count > 0)
        {
            var names = new List<string>();
            for (var i = 0; i < tipos.Count; i++)
            {
                var p = "@t" + i;
                names.Add(p);
                parameters.Add(new(p, tipos[i]));
            }
            where += " AND tipo_producto IN (" + string.Join(",", names) + ")";
        }

        var sits = Split(situacionesCsv);
        if (sits.Count > 0)
        {
            var names = new List<string>();
            for (var i = 0; i < sits.Count; i++)
            {
                var p = "@s" + i;
                names.Add(p);
                parameters.Add(new(p, sits[i]));
            }
            where += " AND id_situacion IN (" + string.Join(",", names) + ")";
        }

        return (where, parameters);
    }

    public async Task<ProductoConsultaResponse> ConsultarAsync(
        int idEntidad, string? marca, int minClientes, string? tipos, string? situaciones)
    {
        var (where, parameters) = BuildFilters(idEntidad, marca, minClientes, tipos, situaciones);
        var response = new ProductoConsultaResponse();

        using var conn = _factory.Create();
        await conn.OpenAsync();

        // total
        using (var cmdCount = new SqlCommand($"SELECT COUNT(*) FROM tfc_vista_maestro_productos {where}", conn))
        {
            foreach (var p in parameters) cmdCount.Parameters.Add(new SqlParameter(p.ParameterName, p.Value));
            response.Total = (int)(await cmdCount.ExecuteScalarAsync() ?? 0);
        }

        // items
        using (var cmd = new SqlCommand($@"
            SELECT id_producto, id_entidad, seccion, categoria, codigo_prod, code, descrip_prod,
                   ncli, tipo_producto, id_situacion, fib, marca, stocke, stockt2, stockt7, stockl3
            FROM tfc_vista_maestro_productos
            {where}
            ORDER BY codigo_prod", conn))
        {
            foreach (var p in parameters) cmd.Parameters.Add(new SqlParameter(p.ParameterName, p.Value));
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                response.Items.Add(new ProductoConsultaItemDto
                {
                    IdProducto = r.GetInt32(0),
                    IdEntidad = r.GetInt32(1),
                    Seccion = r.IsDBNull(2) ? "" : r.GetString(2).Trim(),
                    Categoria = r.IsDBNull(3) ? "" : r.GetString(3).Trim(),
                    Codigo = r.IsDBNull(4) ? "" : r.GetString(4).Trim(),
                    Code = r.IsDBNull(5) ? "" : r.GetString(5).Trim(),
                    Producto = r.IsDBNull(6) ? "" : r.GetString(6).Trim(),
                    NClientes = r.IsDBNull(7) ? 0 : r.GetInt32(7),
                    Tipo = r.IsDBNull(8) ? "" : r.GetString(8).Trim(),
                    Situacion = r.IsDBNull(9) ? "" : r.GetString(9).Trim(),
                    Fui = r.IsDBNull(10) ? "" : r.GetString(10).Trim(),
                    Marca = r.IsDBNull(11) ? "" : r.GetString(11).Trim(),
                    StockTotal = (r.IsDBNull(12) ? 0 : r.GetDouble(12))
                               + (r.IsDBNull(13) ? 0 : r.GetDouble(13))
                               + (r.IsDBNull(14) ? 0 : r.GetDouble(14))
                               + (r.IsDBNull(15) ? 0 : r.GetDouble(15)),
                    CodigoN = null
                });
            }
        }

        return response;
    }

    public async Task<List<ProductoPrincipalDto>> BuscarPrincipalesAsync(
        string? q, int? excluirId, int? idEntidadOrigen)
    {
        var result = new List<ProductoPrincipalDto>();
        var pattern = string.IsNullOrWhiteSpace(q) ? "%" : "%" + q.Trim() + "%";

        using var conn = _factory.Create();
        await conn.OpenAsync();
        // Un destino valido debe tener prioridad 1 y NO pertenecer al proveedor 2 del que
        // se absorbe el codigo (tfc_productos_rgb tambien marca con prioridad 1 el codigo
        // propio de dicho proveedor antes de la unificacion).
        using var cmd = new SqlCommand(@"
            SELECT DISTINCT TOP 50 v.id_producto, v.codigo_prod, v.code, v.brand, v.descrip_prod
            FROM dbo.tfc_vista_maestro_productos v
            INNER JOIN dbo.tfc_productos_rgb r
                    ON r.id_producto_s = v.id_producto AND r.id_prioridad = 1
            WHERE (v.codigo_prod LIKE @q OR v.code LIKE @q OR v.descrip_prod LIKE @q)
              AND (@excluir IS NULL OR v.id_producto <> @excluir)
              AND (@idEntidadOrigen IS NULL OR NOT EXISTS (
                    SELECT 1 FROM dbo.tfc_productos_rgb r2
                    WHERE r2.id_producto_s = v.id_producto
                      AND r2.id_entidad = @idEntidadOrigen
                      AND r2.id_prioridad = 1))
            ORDER BY v.codigo_prod", conn);
        cmd.Parameters.AddWithValue("@q", pattern);
        cmd.Parameters.AddWithValue("@excluir", (object?)excluirId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@idEntidadOrigen", (object?)idEntidadOrigen ?? DBNull.Value);

        using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            result.Add(new ProductoPrincipalDto
            {
                IdProducto = r.GetInt32(0),
                Codigo = r.IsDBNull(1) ? "" : r.GetString(1).Trim(),
                Code = r.IsDBNull(2) ? "" : r.GetString(2).Trim(),
                Proveedor = r.IsDBNull(3) ? "" : r.GetString(3).Trim(),
                Producto = r.IsDBNull(4) ? "" : r.GetString(4).Trim()
            });
        }
        return result;
    }

    private static async Task<bool> EsPrincipalValidoAsync(
        SqlConnection conn, SqlTransaction tx, int idDestino, int? idEntidadOrigen)
    {
        using var cmd = new SqlCommand(@"
            SELECT 1
            FROM dbo.tfc_productos_rgb r
            WHERE r.id_producto_s = @dest
              AND r.id_prioridad = 1
              AND (@idEntidadOrigen IS NULL OR NOT EXISTS (
                    SELECT 1 FROM dbo.tfc_productos_rgb r2
                    WHERE r2.id_producto_s = @dest
                      AND r2.id_entidad = @idEntidadOrigen
                      AND r2.id_prioridad = 1))", conn, tx);
        cmd.Parameters.AddWithValue("@dest", idDestino);
        cmd.Parameters.AddWithValue("@idEntidadOrigen", (object?)idEntidadOrigen ?? DBNull.Value);
        return await cmd.ExecuteScalarAsync() is not null;
    }

    public async Task<UnificarResponse> UnificarAsync(UnificarRequest request)
    {
        if (request?.Unificaciones == null || request.Unificaciones.Count == 0)
            return new UnificarResponse { Ok = true, Procesadas = 0 };

        using var conn = _factory.Create();
        await conn.OpenAsync();
        using var tx = (SqlTransaction)await conn.BeginTransactionAsync();

        try
        {
            var procesadas = 0;
            foreach (var u in request.Unificaciones)
            {
                if (u.IdProductoOrigen == u.IdProductoDestino)
                    throw new InvalidOperationException("No se permite auto-agrupacion (CODIGO = CODIGO N).");

                // Validar que el destino sea un principal del proveedor 1, no un codigo
                // del propio proveedor 2 que tambien figura con prioridad 1.
                if (!await EsPrincipalValidoAsync(conn, tx, u.IdProductoDestino, u.IdEntidadOrigen))
                    throw new InvalidOperationException($"CODIGO N {u.IdProductoDestino} no existe como producto principal valido.");

                // Ejecutar las operaciones obligatorias de la unificacion directamente
                // en la transaccion (sin depender de procedimientos almacenados).
                await AplicarUnificacionAsync(conn, tx, u);

                procesadas++;
            }

            await tx.CommitAsync();
            return new UnificarResponse { Ok = true, Procesadas = procesadas };
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    
    // Aplica las reglas de unificación acorde al requerimiento.
    
    private static async Task AplicarUnificacionAsync(SqlConnection conn, SqlTransaction tx, UnificacionItem item)
    {
        var idOrigen = item.IdProductoOrigen;
        var idDestino = item.IdProductoDestino;
        var idEntidadOrigen = item.IdEntidadOrigen;

        // 0) codigo_prod_p del Producto 1 (prioridad 1), necesario para el paso 3.
        string? codigoProdP1;
        using (var cmd = new SqlCommand(@"
            SELECT TOP 1 codigo_prod_p
            FROM dbo.tfc_productos_rgb
            WHERE id_producto_s = @id_producto_1 AND id_prioridad = 1", conn, tx))
        {
            cmd.Parameters.Add(new SqlParameter("@id_producto_1", SqlDbType.Int) { Value = idDestino });
            codigoProdP1 = (await cmd.ExecuteScalarAsync()) as string;
        }
        if (string.IsNullOrWhiteSpace(codigoProdP1))
            throw new InvalidOperationException($"CODIGO N {idDestino} no existe como producto principal valido.");
        codigoProdP1 = codigoProdP1.Trim();

        // 1) TFC_Productos_Agrupados_RGB: el origen queda como hijo del destino y
        // desaparece de la vista maestro. Upsert por si ya tenia una madre asignada.
        using (var cmd = new SqlCommand(@"
            IF EXISTS (SELECT 1 FROM dbo.TFC_Productos_Agrupados_RGB WHERE id_producto = @id_producto_2)
                UPDATE dbo.TFC_Productos_Agrupados_RGB
                   SET id_producto_madre = @id_producto_1, fecha_modificacion = GETDATE()
                 WHERE id_producto = @id_producto_2
            ELSE
                INSERT INTO dbo.TFC_Productos_Agrupados_RGB (id_producto, id_producto_madre, fecha_modificacion)
                VALUES (@id_producto_2, @id_producto_1, GETDATE())", conn, tx))
        {
            cmd.Parameters.Add(new SqlParameter("@id_producto_2", SqlDbType.Int) { Value = idOrigen });
            cmd.Parameters.Add(new SqlParameter("@id_producto_1", SqlDbType.Int) { Value = idDestino });
            await cmd.ExecuteNonQueryAsync();
        }

        // 2) TFC_Productos_Agrupados_Finales_RGB: reasignar los codigos que tenian
        // al origen como madre y dejar el origen como hijo del destino (upsert).
        using (var cmd = new SqlCommand(@"
            UPDATE dbo.TFC_Productos_Agrupados_Finales_RGB
               SET id_producto_madre = @id_producto_1, fecha_modificacion = GETDATE()
             WHERE id_producto_madre = @id_producto_2;

            IF EXISTS (SELECT 1 FROM dbo.TFC_Productos_Agrupados_Finales_RGB WHERE id_producto = @id_producto_2)
                UPDATE dbo.TFC_Productos_Agrupados_Finales_RGB
                   SET id_producto_madre = @id_producto_1, fecha_modificacion = GETDATE()
                 WHERE id_producto = @id_producto_2
            ELSE
                INSERT INTO dbo.TFC_Productos_Agrupados_Finales_RGB (id_producto, id_producto_madre, fecha_modificacion)
                VALUES (@id_producto_2, @id_producto_1, GETDATE())", conn, tx))
        {
            cmd.Parameters.Add(new SqlParameter("@id_producto_2", SqlDbType.Int) { Value = idOrigen });
            cmd.Parameters.Add(new SqlParameter("@id_producto_1", SqlDbType.Int) { Value = idDestino });
            await cmd.ExecuteNonQueryAsync();
        }

        // 3) tfc_productos_rgb: el registro del Proveedor 2 pasa a prioridad 2 y
        // copia codigo_prod_p, id_producto_a e id_producto_s del principal.
        using (var cmd = new SqlCommand(@"
            UPDATE dbo.tfc_productos_rgb
               SET id_prioridad = 2,
                   codigo_prod_p = @codigo_prod_p_1,
                   id_producto_a = @id_producto_1,
                   id_producto_s = @id_producto_1
             WHERE id_producto_s = @id_producto_2
               AND id_entidad = @id_entidad_prov_2", conn, tx))
        {
            cmd.Parameters.Add(new SqlParameter("@codigo_prod_p_1", SqlDbType.Char, 20) { Value = codigoProdP1 });
            cmd.Parameters.Add(new SqlParameter("@id_producto_1", SqlDbType.Int) { Value = idDestino });
            cmd.Parameters.Add(new SqlParameter("@id_producto_2", SqlDbType.Int) { Value = idOrigen });
            cmd.Parameters.Add(new SqlParameter("@id_entidad_prov_2", SqlDbType.Int) { Value = idEntidadOrigen });
            await cmd.ExecuteNonQueryAsync();
        }

        // 4) Traspaso de stock bodega por bodega solo si el origen tiene stock > 0.
        double stocke = 0, stockt2 = 0, stockt7 = 0, stockl3 = 0;
        using (var cmd = new SqlCommand(@"
            SELECT ISNULL(stocke, 0), ISNULL(stockt2, 0), ISNULL(stockt7, 0), ISNULL(stockl3, 0)
            FROM dbo.tfc_vista_maestro_productos_stock
            WHERE id_producto = @id_producto_2", conn, tx))
        {
            cmd.Parameters.Add(new SqlParameter("@id_producto_2", SqlDbType.Int) { Value = idOrigen });
            using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                stocke = reader.GetDouble(0);
                stockt2 = reader.GetDouble(1);
                stockt7 = reader.GetDouble(2);
                stockl3 = reader.GetDouble(3);
            }
        }

        if (stocke != 0 || stockt2 != 0 || stockt7 != 0 || stockl3 != 0)
        {
            using var cmd = new SqlCommand(@"
                IF NOT EXISTS (SELECT 1 FROM dbo.tfc_vista_maestro_productos_stock WHERE id_producto = @id_producto_1)
                    INSERT INTO dbo.tfc_vista_maestro_productos_stock (id_producto, stocke, stockt2, stockt7, stockl3)
                    VALUES (@id_producto_1, 0, 0, 0, 0);

                UPDATE dbo.tfc_vista_maestro_productos_stock
                   SET stocke = ISNULL(stocke, 0) + @stocke,
                       stockt2 = ISNULL(stockt2, 0) + @stockt2,
                       stockt7 = ISNULL(stockt7, 0) + @stockt7,
                       stockl3 = ISNULL(stockl3, 0) + @stockl3
                 WHERE id_producto = @id_producto_1;

                UPDATE dbo.tfc_vista_maestro_productos_stock
                   SET stocke = 0, stockt2 = 0, stockt7 = 0, stockl3 = 0
                 WHERE id_producto = @id_producto_2", conn, tx);
            cmd.Parameters.Add(new SqlParameter("@id_producto_1", SqlDbType.Int) { Value = idDestino });
            cmd.Parameters.Add(new SqlParameter("@id_producto_2", SqlDbType.Int) { Value = idOrigen });
            cmd.Parameters.Add(new SqlParameter("@stocke", SqlDbType.Float) { Value = stocke });
            cmd.Parameters.Add(new SqlParameter("@stockt2", SqlDbType.Float) { Value = stockt2 });
            cmd.Parameters.Add(new SqlParameter("@stockt7", SqlDbType.Float) { Value = stockt7 });
            cmd.Parameters.Add(new SqlParameter("@stockl3", SqlDbType.Float) { Value = stockl3 });
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

