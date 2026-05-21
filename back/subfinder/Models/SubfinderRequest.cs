namespace SubfinderAPI.Models;

public class SubfinderRequest
{
    /// <summary>
    /// Lista de dominios a procesar (mínimo 1, máximo N)
    /// </summary>
    public required List<string> Domains { get; set; }
}

