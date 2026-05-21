using Microsoft.Extensions.Logging;

namespace BackEnd.Services;

/// <summary>
/// Servicio para validar y limpiar CPEs (Common Platform Enumeration)
/// Previene búsquedas inútiles en NVD con CPEs malformados o inválidos
/// </summary>
public class CpeValidationService
{
    private readonly ILogger<CpeValidationService> _logger;

    // Patrones de textos libres que indican CPEs inválidos
    private static readonly string[] InvalidPatterns = new[]
    {
        "unknown",
        "scaffold",
        "generic",
        "sample",
        "test",
        "demo",
        "dummy",
        "placeholder",
        "unspecified",
        "not vulnerable",
        "no cpe",
    };

    // Caracteres que indican CPEs malformados
    private static readonly char[] InvalidCharacters = new[] { '(', ')', '[', ']', '{', '}', '<', '>' };

    // ✅ NUEVO: Cache de validación con expiración
    private static readonly Dictionary<string, (bool IsValid, DateTime ExpiresAt)> _validationCache = new();
    private const int CacheExpirationMinutes = 60;

    public CpeValidationService(ILogger<CpeValidationService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Valida que un CPE tenga una estructura mínima válida
    /// Un CPE válido debe contener al menos vendor:product
    /// ✅ Implementa caché con expiración
    /// </summary>
    public bool IsValidCpe(string cpe)
    {
        if (string.IsNullOrWhiteSpace(cpe))
        {
            _logger.LogDebug("[CpeValidation] CPE nulo o vacío");
            return false;
        }

        // Remover prefijos estándar
        var cleaned = NormalizeCpe(cpe);

        // ✅ Verificar caché antes
        if (_validationCache.TryGetValue(cleaned, out var cached))
        {
            if (DateTime.UtcNow < cached.ExpiresAt)
            {
                _logger.LogDebug("[CpeValidation] CPE {Cpe} encontrado en caché: {Valid}", cleaned, cached.IsValid);
                return cached.IsValid;
            }
            else
            {
                _validationCache.Remove(cleaned);
            }
        }

        // Realizar validación
        var isValid = PerformValidation(cleaned);

        // ✅ Guardar en caché
        _validationCache[cleaned] = (isValid, DateTime.UtcNow.AddMinutes(CacheExpirationMinutes));

        return isValid;
    }

    /// <summary>
    /// ✅ NUEVO: Lógica de validación separada
    /// </summary>
    private bool PerformValidation(string cleaned)
    {
        // Validar longitud mínima
        if (cleaned.Length < 3)
        {
            _logger.LogDebug("[CpeValidation] CPE muy corto: {Cpe}", cleaned);
            return false;
        }

        // Rechazar CPEs con caracteres inválidos
        if (cleaned.IndexOfAny(InvalidCharacters) >= 0)
        {
            _logger.LogDebug("[CpeValidation] CPE contiene caracteres inválidos: {Cpe}", cleaned);
            return false;
        }

        // Rechazar CPEs que contienen patrones de texto libre
        var lowerCpe = cleaned.ToLowerInvariant();
        foreach (var pattern in InvalidPatterns)
        {
            if (lowerCpe.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogDebug("[CpeValidation] CPE contiene patrón inválido '{Pattern}': {Cpe}", pattern, cleaned);
                return false;
            }
        }

        // Debe contener al menos dos partes separadas por ":"
        var parts = cleaned.Split(':', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
        {
            _logger.LogDebug("[CpeValidation] CPE sin estructura vendor:product: {Cpe}", cleaned);
            return false;
        }

        // Validar que vendor y product no sean vacíos
        if (string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
        {
            _logger.LogDebug("[CpeValidation] CPE con vendor o product vacío: {Cpe}", cleaned);
            return false;
        }

        // ✅ NUEVO: Validar versión si existe
        if (parts.Length > 2 && !IsValidVersion(parts[2]))
        {
            _logger.LogDebug("[CpeValidation] CPE con versión inválida: {Cpe}", cleaned);
            return false;
        }

        // Validar que parezcan nombres razonables
        if (!IsReasonableName(parts[0]) || !IsReasonableName(parts[1]))
        {
            _logger.LogDebug("[CpeValidation] CPE con vendor o product no razonable: {Cpe}", cleaned);
            return false;
        }

        _logger.LogDebug("[CpeValidation] CPE válido: {Cpe}", cleaned);
        return true;
    }

    /// <summary>
    /// Valida múltiples CPEs y retorna solo los válidos
    /// </summary>
    public List<string> FilterValidCpes(List<string> cpes)
    {
        var validCpes = cpes
            .Where(cpe => IsValidCpe(cpe))
            .Select(NormalizeCpe)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        _logger.LogInformation("[CpeValidation] Filtrados CPEs: {Input} entrada(s) → {Output} válido(s)",
            cpes.Count, validCpes.Count);

        return validCpes;
    }

    /// <summary>
    /// Normaliza un CPE removiendo prefijos y estandarizando formato
    /// Entrada: "cpe:/a:nginx:nginx:1.21.6" o "cpe:2.3:a:nginx:nginx:1.21.6:..."
    /// Salida: "nginx:nginx:1.21.6"
    /// </summary>
    public string NormalizeCpe(string cpe)
    {
        if (string.IsNullOrWhiteSpace(cpe))
            return cpe;

        var cleaned = cpe.Trim();

        // Remover prefijos de formato URI (cpe:/ o cpe:/a: o cpe:/o:)
        if (cleaned.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned.Substring(5);
            // Remover el tipo de componente (a:, o:, h:) si existe
            if (cleaned.Length > 2 && cleaned[1] == ':')
            {
                cleaned = cleaned.Substring(2);
            }
        }
        // Remover prefijo de formato 2.3 (cpe:2.3:a:)
        else if (cleaned.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase))
        {
            var parts = cleaned.Split(':');
            if (parts.Length >= 5)
            {
                // parts[0]="cpe", parts[1]="2.3", parts[2]="a", parts[3]=vendor, parts[4]=product, parts[5]=version...
                cleaned = $"{parts[3]}:{parts[4]}" + (parts.Length > 5 ? $":{parts[5]}" : "");
            }
        }
        // Remover prefijo simple "cpe:" si existe
        else if (cleaned.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned.Substring(4);
        }

        // Convertir a minúsculas para consistencia
        return cleaned.ToLowerInvariant();
    }

    /// <summary>
    /// Extrae vendor, product y version de un CPE normalizado
    /// Espera formato: "vendor:product:version"
    /// </summary>
    public (string vendor, string product, string version) ExtractComponents(string normalizedCpe)
    {
        if (string.IsNullOrWhiteSpace(normalizedCpe))
            return ("", "", "");

        var parts = normalizedCpe.Split(':', StringSplitOptions.RemoveEmptyEntries);

        var vendor = parts.Length > 0 ? parts[0] : "";
        var product = parts.Length > 1 ? parts[1] : "";
        var version = parts.Length > 2 ? parts[2] : "";

        return (vendor, product, version);
    }

    /// <summary>
    /// Formatea un CPE al formato 2.3 estándar
    /// Entrada: "nginx:nginx:1.21.6"
    /// Salida: "cpe:2.3:a:nginx:nginx:1.21.6:*:*:*:*:*:*:*"
    /// </summary>
    public string FormatToCpe23Standard(string normalizedCpe, string componentType = "a")
    {
        if (string.IsNullOrWhiteSpace(normalizedCpe))
            return "";

        var (vendor, product, version) = ExtractComponents(normalizedCpe);

        if (string.IsNullOrEmpty(vendor) || string.IsNullOrEmpty(product))
            return "";

        // Componente Type: a=application, o=operating system, h=hardware
        return $"cpe:2.3:{componentType}:{vendor}:{product}:{version}:*:*:*:*:*:*:*";
    }

    /// <summary>
    /// Verifica si un nombre parece razonable (no es solo números o caracteres especiales)
    /// </summary>
    private static bool IsReasonableName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        // Debe tener al menos una letra y permitir guiones, guiones bajos
        return System.Text.RegularExpressions.Regex.IsMatch(name, @"^[a-zA-Z0-9\-_\.]+$") &&
               name.Any(char.IsLetter);
    }

    /// <summary>
    /// ✅ NUEVO: Valida que la versión tenga formato semántico válido
    /// </summary>
    private bool IsValidVersion(string version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return false;

        // Valores validos en CPE 2.3 para version no especificada/no aplica
        if (version == "*" || version == "-" || version.Equals("na", StringComparison.OrdinalIgnoreCase))
            return true;

        // Permitir formatos de version habituales: 1.0, 1.0.0, 9.6p1, 1.0.0-rc1, 1.0.0+build123
        return System.Text.RegularExpressions.Regex.IsMatch(
            version,
            @"^[a-zA-Z0-9]+([\.\-_][a-zA-Z0-9]+)*$");
    }

    /// <summary>
    /// ✅ NUEVO: Limpiar caché manualmente (útil para tests)
    /// </summary>
    public void ClearCache()
    {
        _validationCache.Clear();
        _logger.LogInformation("[CpeValidation] Caché de validación limpiado");
    }

    /// <summary>
    /// Obtiene información detallada de validación para logging
    /// </summary>
    public string GetValidationDetails(string cpe)
    {
        var normalized = NormalizeCpe(cpe);
        var (vendor, product, version) = ExtractComponents(normalized);
        var isValid = IsValidCpe(cpe);

        return $"Original: {cpe} | Normalizado: {normalized} | Vendor: {vendor} | Product: {product} | Version: {version} | Válido: {isValid}";
    }
}


