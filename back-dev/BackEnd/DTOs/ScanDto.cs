﻿namespace BackEnd.DTOs;

public class ScanDto
{
    public Guid Id { get; set; }
    public Guid FkUsuario { get; set; }
    public int Periodo { get; set; }
    public string? Nombre { get; set; }
    public string Estado { get; set; } = null!;
    public DateTime FechaCreacion { get; set; }
    public int TotalTargets { get; set; }
    public int TotalHallazgos { get; set; }
    public int Criticos { get; set; }
    public int Altos { get; set; }
    public int Medios { get; set; }
    public int Bajos { get; set; }
    public bool EnriquecimientoNvdPendiente { get; set; }
    public string? FaseActual { get; set; }
}

public class CreateScanDto
{
    public int Periodo { get; set; }
    public string? Nombre { get; set; }
    public List<CreateTargetUsuarioDto>? Targets { get; set; }
}
