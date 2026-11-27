namespace SandeExam.Api.Models.Dtos;

public class ProveedorDto
{
    public int IdEntidad { get; set; }
    public string Rut { get; set; } = string.Empty;
    public string Abreviacion { get; set; } = string.Empty;
    public string RazonSocial { get; set; } = string.Empty;
}
