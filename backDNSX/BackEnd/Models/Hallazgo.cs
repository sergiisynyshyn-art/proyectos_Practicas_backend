﻿using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class Hallazgo
{
    public Guid IdTargets { get; set; }
    public Guid IdCpe { get; set; }
    public string Herramientas { get; set; } = null!;
    
    // Relaciones
    [JsonIgnore]
    public Target Target { get; set; } = null!;
    public CPE CPE { get; set; } = null!;
}

