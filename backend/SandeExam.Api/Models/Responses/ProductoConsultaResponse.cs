using SandeExam.Api.Models.Dtos;

public class ProductoConsultaResponse
{
    public int Total { get; set; }
    public List<ProductoConsultaItemDto> Items { get; set; } = new();
}
