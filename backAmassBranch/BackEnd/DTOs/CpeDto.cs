namespace BackEnd.DTOs;

public class CpeDto
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string UrlCpe { get; set; } = null!;
}

public class CreateCpeDto
{
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string UrlCpe { get; set; } = null!;
}

