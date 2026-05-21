namespace BackEnd.DTOs;

public class CpeDto
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string UrlCpe { get; set; } = null!;
    public string Parte { get; set; } = "a";
    public string Update { get; set; } = "*";
    public string Edition { get; set; } = "*";
    public string Language { get; set; } = "*";
    public string SwEdition { get; set; } = "*";
    public string TargetSw { get; set; } = "*";
    public string TargetHw { get; set; } = "*";
    public string Other { get; set; } = "*";
}

public class CreateCpeDto
{
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string UrlCpe { get; set; } = null!;
    public string? Parte { get; set; }
    public string? Update { get; set; }
    public string? Edition { get; set; }
    public string? Language { get; set; }
    public string? SwEdition { get; set; }
    public string? TargetSw { get; set; }
    public string? TargetHw { get; set; }
    public string? Other { get; set; }
}
