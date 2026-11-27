-- Verificacion caso RC506-O -> RC506
SELECT id_producto, stocke, stockt2, stockt7, stockl3
FROM tfc_vista_maestro_productos_stock
WHERE id_producto IN (2142, 675212);

SELECT id_entidad, codigo_prod_p, id_producto_a, id_producto_s, id_prioridad
FROM tfc_productos_rgb
WHERE id_entidad IN (10983, 14042) AND id_producto_s IN (2142, 675212);

SELECT * FROM TFC_Productos_Agrupados_RGB WHERE id_producto = 675212;
SELECT * FROM TFC_Productos_Agrupados_Finales_RGB WHERE id_producto = 675212;