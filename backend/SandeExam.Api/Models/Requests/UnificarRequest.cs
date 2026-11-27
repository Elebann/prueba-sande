namespace SandeExam.Api.Models.Requests;

public class UnificacionItem
{
    public int IdProductoOrigen { get; set; }
    public int IdEntidadOrigen { get; set; }
    public int IdProductoDestino { get; set; }
}

public class UnificarRequest
{
    public List<UnificacionItem> Unificaciones { get; set; } = new();
}