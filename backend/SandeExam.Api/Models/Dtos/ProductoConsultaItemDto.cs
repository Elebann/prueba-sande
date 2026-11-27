namespace SandeExam.Api.Models.Dtos;

public class ProductoConsultaItemDto
{
    public int IdProducto { get; set; }
    public int IdEntidad { get; set; }
    public string Seccion { get; set; } = string.Empty;
    public string Categoria { get; set; } = string.Empty;
    public string Codigo { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Producto { get; set; } = string.Empty;
    public int NClientes { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Situacion { get; set; } = string.Empty;
    public string Fui { get; set; } = string.Empty;
    public string Marca { get; set; } = string.Empty;
    public double StockTotal { get; set; }
    public string? CodigoN { get; set; }
}
