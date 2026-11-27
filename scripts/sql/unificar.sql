-- Script de unificacion: CODIGO (proveedor 2) -> CODIGO N (proveedor 1)
-- Ejemplo: RC506-O (675212, D-OTERO D) -> RC506 (2142, ENERPAC)
--
-- Parametros (ajustar segun el caso):
--   @id_producto_2        = codigo absorbido (proveedor 2)
--   @id_entidad_prov_2    = id_entidad del proveedor 2
--   @id_producto_1        = codigo principal (proveedor 1)
-- Solo para verificación manual. No se usa.

DECLARE @id_producto_2 INT = 675212;
DECLARE @id_entidad_prov_2 INT = 10983;
DECLARE @id_producto_1 INT = 2142;

BEGIN TRAN;

BEGIN TRY
    -- 0) codigo_prod_p del producto 1 (prioridad 1)
    DECLARE @codigo_prod_p_1 CHAR(20);
    SELECT TOP 1 @codigo_prod_p_1 = codigo_prod_p
    FROM dbo.tfc_productos_rgb
    WHERE id_producto_s = @id_producto_1 AND id_prioridad = 1;

    IF @codigo_prod_p_1 IS NULL
    BEGIN
        RAISERROR('CODIGO N no existe como producto principal.', 16, 1);
        ROLLBACK TRAN;
        RETURN;
    END

    -- 1) TFC_Productos_Agrupados_RGB (upsert)
    IF EXISTS (SELECT 1 FROM dbo.TFC_Productos_Agrupados_RGB WHERE id_producto = @id_producto_2)
        UPDATE dbo.TFC_Productos_Agrupados_RGB
           SET id_producto_madre = @id_producto_1, fecha_modificacion = GETDATE()
         WHERE id_producto = @id_producto_2;
    ELSE
        INSERT INTO dbo.TFC_Productos_Agrupados_RGB (id_producto, id_producto_madre, fecha_modificacion)
        VALUES (@id_producto_2, @id_producto_1, GETDATE());

    -- 2) TFC_Productos_Agrupados_Finales_RGB: reasignar madres previas
    UPDATE dbo.TFC_Productos_Agrupados_Finales_RGB
       SET id_producto_madre = @id_producto_1, fecha_modificacion = GETDATE()
     WHERE id_producto_madre = @id_producto_2;

    -- upsert del origen
    IF EXISTS (SELECT 1 FROM dbo.TFC_Productos_Agrupados_Finales_RGB WHERE id_producto = @id_producto_2)
        UPDATE dbo.TFC_Productos_Agrupados_Finales_RGB
           SET id_producto_madre = @id_producto_1, fecha_modificacion = GETDATE()
         WHERE id_producto = @id_producto_2;
    ELSE
        INSERT INTO dbo.TFC_Productos_Agrupados_Finales_RGB (id_producto, id_producto_madre, fecha_modificacion)
        VALUES (@id_producto_2, @id_producto_1, GETDATE());

    -- 3) tfc_productos_rgb: proveedor 2 -> prioridad 2, apuntando al principal
    UPDATE dbo.tfc_productos_rgb
       SET id_prioridad = 2,
           codigo_prod_p = @codigo_prod_p_1,
           id_producto_a = @id_producto_1,
           id_producto_s = @id_producto_1
     WHERE id_producto_s = @id_producto_2 AND id_entidad = @id_entidad_prov_2;

    -- 4) Traspaso de stock (bodega por bodega)
    DECLARE @e FLOAT, @t2 FLOAT, @t7 FLOAT, @l3 FLOAT;
    SELECT @e = ISNULL(stocke,0), @t2 = ISNULL(stockt2,0),
           @t7 = ISNULL(stockt7,0), @l3 = ISNULL(stockl3,0)
    FROM dbo.tfc_vista_maestro_productos_stock
    WHERE id_producto = @id_producto_2;

    IF (@e <> 0 OR @t2 <> 0 OR @t7 <> 0 OR @l3 <> 0)
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM dbo.tfc_vista_maestro_productos_stock WHERE id_producto = @id_producto_1)
            INSERT INTO dbo.tfc_vista_maestro_productos_stock (id_producto, stocke, stockt2, stockt7, stockl3)
            VALUES (@id_producto_1, 0, 0, 0, 0);

        UPDATE dbo.tfc_vista_maestro_productos_stock
           SET stocke = stocke + @e,
               stockt2 = stockt2 + @t2,
               stockt7 = stockt7 + @t7,
               stockl3 = stockl3 + @l3
         WHERE id_producto = @id_producto_1;

        UPDATE dbo.tfc_vista_maestro_productos_stock
           SET stocke = 0, stockt2 = 0, stockt7 = 0, stockl3 = 0
         WHERE id_producto = @id_producto_2;
    END

    COMMIT TRAN;
END TRY
BEGIN CATCH
    ROLLBACK TRAN;
    THROW;
END CATCH