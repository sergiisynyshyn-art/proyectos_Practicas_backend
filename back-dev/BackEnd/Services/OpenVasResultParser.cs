using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Text.Json;
using BackEnd.DTOs;
using Microsoft.Extensions.Logging;

namespace BackEnd.Services;

/// <summary>
/// Parsea respuestas XML o JSON de OpenVAS y convierte a DTOs de vulnerabilidades.
/// Sincronizado con la lógica profesional de OpenVasBridgeApi.
/// </summary>
public class OpenVasResultParser
{
    private readonly ILogger? _logger;

    private static readonly Regex CveFromTextRegex = new(@"CVE-\d{4}-\d{4,}", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CpeFromTagsRegex = new(@"cpe[:=](cpe:[^\s|&,;]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Cpe23FromTextRegex = new(@"cpe:2\.3:[aoh]:[^:\s]+:[^:\s]+:[^:\s]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CpeUriFromTextRegex = new(@"cpe:/[aoh]:[^:\s]+:[^:\s]+(?::[^\s]*)?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public OpenVasResultParser(ILogger? logger = null)
    {
        _logger = logger;
    }

    public OpenVasScanResultDto ParseOpenVasResponse(string? response)
    {
        var result = new OpenVasScanResultDto
        {
            Status = "empty",
            RawXmlResponse = response,
            Vulnerabilities = new List<OpenVasVulnerabilityDto>(),
            ExtractedCpes = new Dictionary<string, (string vendor, string product, string version)>()
        };

        if (string.IsNullOrWhiteSpace(response)) return result;

        string? xmlToParse = response;

        // Soporte para JSON wrapping si viene del microservicio orquestador
        if (response.TrimStart().StartsWith("{"))
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(response))
                {
                    var root = doc.RootElement;
                    if (root.TryGetProperty("status", out var s)) result.Status = s.GetString() ?? "unknown";
                    if (root.TryGetProperty("taskId", out var t)) result.TaskId = t.GetString();
                    
                    if (root.TryGetProperty("reportXml", out var r)) xmlToParse = r.GetString();
                    else if (root.TryGetProperty("ReportXml", out r)) xmlToParse = r.GetString();
                    
                    // Si el JSON ya trae CPEs enriquecidos, capturarlos
                    if (root.TryGetProperty("cpesEnriquecidos", out var c)) 
                        result.ExtractedCpes = ParseCpesFromCpesEnriquecidos(c);
                }
            }
            catch (Exception ex)
            {
                _logger?.LogWarning("Error parseando JSON de OpenVAS, intentando como XML puro: {Msg}", ex.Message);
                xmlToParse = response;
            }
        }

        if (!string.IsNullOrWhiteSpace(xmlToParse)) 
            ParseXmlReport(xmlToParse, result);
        
        return result;
    }

    private void ParseXmlReport(string xmlResponse, OpenVasScanResultDto result)
    {
        try
        {
            var doc = XDocument.Parse(xmlResponse);
            var resultElements = doc.Descendants("result").ToList();
            
            _logger?.LogInformation("[Parser] Elementos <result> encontrados: {Count}", resultElements.Count);

            var severityCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "Critical", 0 }, { "High", 0 }, { "Medium", 0 }, { "Low", 0 }, { "Log", 0 }
            };

            foreach (var resultElem in resultElements)
            {
                var vuln = ParseResultElement(resultElem);
                if (vuln != null)
                {
                    result.Vulnerabilities.Add(vuln);
                    
                    // Contadores
                    var sev = vuln.Severity ?? "Log";
                    if (severityCounts.ContainsKey(sev)) severityCounts[sev]++;

                    // Extraer CPEs para el diccionario global
                    foreach (var cpe in vuln.Cpes)
                    {
                        if (!IsCanonicalCpe(cpe)) continue;
                        if (!result.ExtractedCpes.ContainsKey(cpe))
                        {
                            result.ExtractedCpes[cpe] = ParseCpeParts(cpe);
                        }
                    }
                }
            }

            result.Total = result.Vulnerabilities.Count;
            result.Critical = severityCounts["Critical"];
            result.High = severityCounts["High"];
            result.Medium = severityCounts["Medium"];
            result.Low = severityCounts["Low"];
            result.LogLevel = severityCounts["Log"];
            result.Status = result.Vulnerabilities.Count > 0 ? "completed" : "empty";

            // Fallback si no hay resultados pero hay info de task
            if (resultElements.Count == 0)
            {
                var task = doc.Descendants("task").FirstOrDefault();
                if (task != null)
                {
                    result.ScanId = task.Attribute("id")?.Value;
                    result.Status = task.Element("status")?.Value ?? "unknown";
                }
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error parseando XML de OpenVAS");
            result.Status = "error";
        }
    }

    private OpenVasVulnerabilityDto? ParseResultElement(XElement resultElem)
    {
        var nvtElem = resultElem.Element("nvt");
        if (nvtElem == null) return null;

        var name = nvtElem.Element("name")?.Value ?? resultElem.Element("name")?.Value;
        var description = resultElem.Element("description")?.Value ?? nvtElem.Element("summary")?.Value ?? nvtElem.Element("description")?.Value;
        
        var hostElem = resultElem.Element("host");
        var host = hostElem?.Value?.Trim() ?? hostElem?.Attribute("name")?.Value ?? "";
        
        var port = resultElem.Element("port")?.Value?.Trim() ?? "";

        var vuln = new OpenVasVulnerabilityDto
        {
            Nvt = nvtElem.Attribute("id")?.Value,
            Name = name,
            Description = description,
            Host = host,
            Port = port,
            Created = nvtElem.Element("creation_time")?.Value,
            Modified = nvtElem.Element("modification_time")?.Value
        };

        // Severidad numérica
        var sevVal = resultElem.Element("severity")?.Value;
        if (double.TryParse(sevVal, System.Globalization.CultureInfo.InvariantCulture, out var score))
        {
            vuln.CvssScore = score;
            vuln.Severity = NormalizeSeverity(score);
        }
        else
        {
            vuln.Severity = resultElem.Element("threat")?.Value ?? "Log";
        }

        // Extraer CVEs y CPEs (Lógica profesional)
        ExtractCves(resultElem, nvtElem, vuln);
        ExtractCpes(resultElem, nvtElem, vuln);

        return vuln;
    }

    private void ExtractCves(XElement resultElem, XElement nvtElem, OpenVasVulnerabilityDto vuln)
    {
        // 1. Refs
        var refs = nvtElem.Element("refs")?.Elements("ref");
        if (refs != null)
        {
            foreach (var r in refs)
            {
                var id = r.Attribute("id")?.Value;
                if (!string.IsNullOrEmpty(id) && id.StartsWith("CVE-") && id != "NOCVE")
                    AddUnique(vuln.Cves, id.ToUpperInvariant());
            }
        }

        // 2. Tags
        var tags = nvtElem.Element("tags")?.Value;
        if (!string.IsNullOrEmpty(tags))
        {
            foreach (Match m in CveFromTextRegex.Matches(tags))
                AddUnique(vuln.Cves, m.Value.ToUpperInvariant());
        }

        // 3. Description Fallback
        if (vuln.Cves.Count == 0 && !string.IsNullOrEmpty(vuln.Description))
        {
            foreach (Match m in CveFromTextRegex.Matches(vuln.Description))
                AddUnique(vuln.Cves, m.Value.ToUpperInvariant());
        }
    }

    private void ExtractCpes(XElement resultElem, XElement nvtElem, OpenVasVulnerabilityDto vuln)
    {
        // 1. Refs
        var refs = nvtElem.Element("refs")?.Elements("ref");
        if (refs != null)
        {
            foreach (var r in refs)
            {
                var id = r.Attribute("id")?.Value;
                if (string.IsNullOrWhiteSpace(id) || !id.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase)) continue;

                var normalized = NormalizeCpe(id);
                if (IsCanonicalCpe(normalized))
                    AddUnique(vuln.Cpes, normalized);
            }
        }

        // 2. Tags (cpe=cpe:2.3:...)
        var tags = nvtElem.Element("tags")?.Value;
        if (!string.IsNullOrEmpty(tags))
        {
            foreach (Match m in CpeFromTagsRegex.Matches(tags))
            {
                var normalized = NormalizeCpe(m.Groups[1].Value);
                if (IsCanonicalCpe(normalized))
                    AddUnique(vuln.Cpes, normalized);
            }
        }

        // 3. Description
        if (vuln.Cpes.Count == 0 && !string.IsNullOrEmpty(vuln.Description))
        {
            foreach (Match m in Cpe23FromTextRegex.Matches(vuln.Description))
            {
                var normalized = NormalizeCpe(m.Value);
                if (IsCanonicalCpe(normalized))
                    AddUnique(vuln.Cpes, normalized);
            }

            foreach (Match m in CpeUriFromTextRegex.Matches(vuln.Description))
            {
                var normalized = NormalizeCpe(m.Value);
                if (IsCanonicalCpe(normalized))
                    AddUnique(vuln.Cpes, normalized);
            }
        }
    }

    private void AddUnique(List<string> list, string value)
    {
        if (!list.Contains(value, StringComparer.OrdinalIgnoreCase))
            list.Add(value);
    }

    private string NormalizeSeverity(double score)
    {
        return score switch 
        { 
            >= 9.0 => "Critical", 
            >= 7.0 => "High", 
            >= 4.0 => "Medium", 
            >= 0.1 => "Low", 
            _ => "Log" 
        };
    }

    private (string vendor, string product, string version) ParseCpeParts(string cpe)
    {
        try
        {
            if (cpe.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = cpe.Split(':');
                if (parts.Length >= 6) return (parts[3], parts[4], parts[5] == "*" ? "" : parts[5]);
            }
            else if (cpe.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase))
            {
                var clean = cpe[5..];
                var parts = clean.Split(':');
                if (parts.Length >= 2) return (parts[0], parts[1], parts.Length > 2 ? parts[2] : "");
            }
        }
        catch {}
        return ("unknown", "unknown", "");
    }

    private static string NormalizeCpe(string cpe)
    {
        if (string.IsNullOrWhiteSpace(cpe)) return string.Empty;

        var value = cpe.Trim();
        if (value.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase))
            return value;

        if (value.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase))
        {
            var withoutPrefix = value[5..];
            var parts = withoutPrefix.Split(':', StringSplitOptions.None);
            if (parts.Length >= 3)
            {
                var normalized = new string[11];
                Array.Fill(normalized, "*");

                for (var i = 0; i < Math.Min(parts.Length, 11); i++)
                    normalized[i] = string.IsNullOrWhiteSpace(parts[i]) ? "*" : parts[i];

                return $"cpe:2.3:{string.Join(":", normalized)}";
            }
        }

        return value;
    }

    private static bool IsCanonicalCpe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var cpe = value.Trim();
        return cpe.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase)
               || cpe.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase);
    }

    private Dictionary<string, (string vendor, string product, string version)> ParseCpesFromCpesEnriquecidos(JsonElement cpesElement)
    {
        var cpes = new Dictionary<string, (string vendor, string product, string version)>();
        try
        {
            if (cpesElement.ValueKind != JsonValueKind.Array) return cpes;

            foreach (var item in cpesElement.EnumerateArray())
            {
                var cpeKeyRaw = item.TryGetProperty("cpeKey", out var cpeKeyEl)
                    ? cpeKeyEl.GetString()
                    : null;

                var normalizedKey = NormalizeCpe(cpeKeyRaw ?? string.Empty);
                if (!IsCanonicalCpe(normalizedKey))
                    continue;

                cpes[normalizedKey] = ParseCpeParts(normalizedKey);
            }
        }
        catch
        {
            // Ignorar payload parcial y devolver lo valido.
        }
        return cpes;
    }
}
