namespace BackEnd.DTOs;

public class CveDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public string? CveId { get; set; }  // Alias para integraciones NVD
    public decimal ScoreCvss { get; set; }
    public double CvssScore { get; set; }  // Alias para integraciones NVD
    public string? CvssVector { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public DateTime PublishedDate { get; set; }  // Alias para integraciones NVD
    public DateTime FechaModificacion { get; set; }
    public DateTime ModifiedDate { get; set; }
    public string Descripcion { get; set; } = null!;
    public string? Description { get; set; }  // Alias para integraciones NVD
    public string Referencias { get; set; } = "[]";
    public string Cwes { get; set; } = "[]";
}

public class CreateCveDto
{
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public DateTime? FechaModificacion { get; set; }
    public string Descripcion { get; set; } = null!;
    public string? Referencias { get; set; }
    public string? Cwes { get; set; }
    public string? CvssVector { get; set; }
}

public class CveDetailDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public DateTime FechaModificacion { get; set; }
    public string Descripcion { get; set; } = null!;
    public string? CvssVector { get; set; }
    public IReadOnlyList<string> Cwes { get; set; } = [];
    public IReadOnlyList<string> Referencias { get; set; } = [];
    public int TotalCpes { get; set; }
    public int TotalVendors { get; set; }
    public int TotalProductos { get; set; }
    public IReadOnlyList<CveDetailCpeDto> Cpes { get; set; } = [];
}

public class CveDetailCpeDto
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string? DisplayName { get; set; }
    public string UrlCpe { get; set; } = null!;
    public string Parte { get; set; } = null!;
    public string Update { get; set; } = null!;
    public string Edition { get; set; } = null!;
    public string Language { get; set; } = null!;
    public string SwEdition { get; set; } = null!;
    public string TargetSw { get; set; } = null!;
    public string TargetHw { get; set; } = null!;
    public string Other { get; set; } = null!;
}
