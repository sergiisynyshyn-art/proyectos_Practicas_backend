using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace OpenVasBridgeApi.Services;

/// <summary>
/// Parser profesional para reportes XML de OpenVAS (GMP Protocol, immauss/openvas 22.4+).
/// Usa XDocument (LINQ to XML) para acceso completo al DOM.
/// 
/// Estructura real del XML de GMP get_reports:
/// <![CDATA[
/// <get_reports_response>
///   <report id="...">
///     <report id="...">
///       <results>
///         <result id="...">
///           <nvt oid="1.3.6.1...">
///             <name>...</name>
///             <refs>
///               <ref type="cve" id="CVE-2024-1234"/>
///               <ref type="cpe" id="cpe:/a:vendor:product:version"/>
///             </refs>
///             <tags>cvss_base=7.5|cpe=cpe:2.3:a:vendor:product:version:*:*:*:*:*:*:*</tags>
///           </nvt>
///           <host>192.168.1.1</host>
///           <port>443/tcp</port>
///           <severity>7.5</severity>
///           <description>...</description>
///         </result>
///       </results>
///     </report>
///   </report>
/// </get_reports_response>
/// ]]>
/// </summary>
public sealed class OpenVasResultParser(ILogger? logger = null)
{
    // ── Compiled Regexes ──────────────────────────────────────────────
    private static readonly Regex CveFromTextRegex = new(
        @"CVE-\d{4}-\d{4,}",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex CpeFromTagsRegex = new(
        @"cpe[:=](cpe:[^\s|&,;]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex Cpe23FromTextRegex = new(
        @"cpe:2\.3:[aoh]:[^:\s]+:[^:\s]+:[^:\s]*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex CpeUriFromTextRegex = new(
        @"cpe:/[aoh]:[^:\s]+:[^:\s]+(?::[^\s]*)?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // ── Public API ────────────────────────────────────────────────────

    public OpenVasScanResult ParseXmlReport(string? xmlReport)
    {
        var result = new OpenVasScanResult();

        if (string.IsNullOrWhiteSpace(xmlReport))
        {
            logger?.LogWarning("[OpenVas Parser] Reporte XML vacio");
            return result;
        }

        try
        {
            var doc = XDocument.Parse(xmlReport);
            ParseResultsFromDocument(doc, result);

            LogSummary(result);
        }
        catch (System.Xml.XmlException xmlEx)
        {
            logger?.LogWarning(xmlEx, "[OpenVas Parser] XML malformado, intentando reparar...");
            try
            {
                var repaired = RepairXml(xmlReport);
                var doc = XDocument.Parse(repaired);
                ParseResultsFromDocument(doc, result);
                logger?.LogInformation("[OpenVas Parser] XML reparado y parseado: {Count} vulnerabilidades", result.Total);
                LogSummary(result);
            }
            catch (Exception innerEx)
            {
                logger?.LogError(innerEx, "[OpenVas Parser] Error parseando XML incluso tras reparacion; aplicando parser por fragmentos...");
                ParseResultsFromFragments(xmlReport, result);
                LogSummary(result);
            }
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "[OpenVas Parser] Error parseando XML");
            ParseResultsFromFragments(xmlReport, result);
            LogSummary(result);
        }

        return result;
    }

    private void LogSummary(OpenVasScanResult result)
    {
        logger?.LogInformation("[OpenVas Parser] ========== RESUMEN FINAL ==========");
        logger?.LogInformation("[OpenVas Parser] Total vulnerabilidades: {Total}", result.Total);
        logger?.LogInformation("[OpenVas Parser] CPEs unicos extraidos: {CpeCount}", result.ExtractedCpes.Count);

        var vulnWithCves = result.Vulnerabilities.Count(v => v.Cves.Count > 0);
        var vulnWithCpes = result.Vulnerabilities.Count(v => v.Cpes.Count > 0);
        logger?.LogInformation("[OpenVas Parser] Vulnerabilidades con CVEs: {Count}", vulnWithCves);
        logger?.LogInformation("[OpenVas Parser] Vulnerabilidades con CPEs: {Count}", vulnWithCpes);

        if (result.Vulnerabilities.Count > 0)
        {
            var first = result.Vulnerabilities[0];
            logger?.LogInformation("[OpenVas Parser] Primera vulnerabilidad:");
            logger?.LogInformation("[OpenVas Parser]   - Name: {Name}", first.Name?[..Math.Min(80, first.Name?.Length ?? 0)]);
            logger?.LogInformation("[OpenVas Parser]   - CVEs: {Cves}", first.Cves.Count > 0 ? string.Join(", ", first.Cves.Take(3)) : "none");
            logger?.LogInformation("[OpenVas Parser]   - CPEs: {Cpes}", first.Cpes.Count > 0 ? string.Join(", ", first.Cpes.Take(3)) : "none");
        }

        logger?.LogInformation("[OpenVas Parser] ==============================");
    }

    // ── Core parsing ──────────────────────────────────────────────────

    private void ParseResultsFromDocument(XDocument doc, OpenVasScanResult result)
    {
        // OpenVAS get_reports devuelve: <get_reports_response>/<report>/<report>/<results>/<result>
        // OpenVAS get_results devuelve: <get_results_response>/<result>
        // Buscamos <result> en cualquier nivel del árbol
        var resultElements = doc.Descendants("result").ToList();

        logger?.LogInformation("[OpenVas Parser] Elementos <result> encontrados: {Count}", resultElements.Count);

        if (resultElements.Count == 0)
        {
            // Log para diagnóstico
            var rootName = doc.Root?.Name.LocalName ?? "null";
            var childNames = doc.Root?.Elements().Select(e => e.Name.LocalName).Distinct().ToList() ?? [];
            logger?.LogWarning("[OpenVas Parser] Sin <result>. Root: {Root}, Hijos: [{Children}]",
                rootName, string.Join(", ", childNames));
            return;
        }

        var cpeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var resultElem in resultElements)
        {
            try
            {
                var vuln = ParseSingleResult(resultElem);
                if (vuln is null || string.IsNullOrEmpty(vuln.Name))
                    continue;

                // Actualizar contadores de severidad
                UpdateSeverityCounts(result, vuln.Severity);

                // Recolectar CPEs únicos en formato 2.3
                foreach (var cpe in vuln.Cpes.Where(c =>
                    c.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase) ||
                    c.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase)))
                {
                    cpeSet.Add(cpe);
                }

                result.Vulnerabilities.Add(vuln);
                result.Total++;
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "[OpenVas Parser] Error parseando resultado individual");
            }
        }

        // Construir diccionario de CPEs únicos extraídos
        foreach (var cpe in cpeSet)
        {
            result.ExtractedCpes[cpe] = ParseCpeParts(cpe);
        }
    }

    /// <summary>
    /// Parsea un solo <result> de OpenVAS extrayendo todos los datos disponibles.
    /// </summary>
    private OpenVasVulnerability? ParseSingleResult(XElement resultElem)
    {
        var nvtElem = resultElem.Element("nvt");

        // Extraer nombre: puede estar en <nvt>/<name> o directamente en <name>
        var name = nvtElem?.Element("name")?.Value ?? resultElem.Element("name")?.Value;

        // Extraer host — puede ser texto directo o tener subnodos
        var hostElem = resultElem.Element("host");
        var host = hostElem?.Value?.Trim() ?? "";
        // Si tiene un atributo o hijo <hostname>, usarlo
        if (string.IsNullOrEmpty(host))
            host = hostElem?.Attribute("name")?.Value ?? "";

        var port = resultElem.Element("port")?.Value?.Trim() ?? "";

        // Extraer severidad (CVSS score numérico)
        decimal severity = 0;
        var severityStr = resultElem.Element("severity")?.Value;
        if (!string.IsNullOrEmpty(severityStr))
            decimal.TryParse(severityStr, System.Globalization.CultureInfo.InvariantCulture, out severity);

        // Threat como fallback para severidad textual
        var threat = resultElem.Element("threat")?.Value ?? "Log";

        // Descripción
        var description = resultElem.Element("description")?.Value ?? "";

        // ── Extraer CVEs (múltiples fuentes, en orden de prioridad) ──

        var cves = new List<string>();

        // Fuente 1: <nvt>/<refs>/<ref type="cve" id="CVE-..."/>  (GMP estándar)
        if (nvtElem is not null)
        {
            var refsElem = nvtElem.Element("refs");
            if (refsElem is not null)
            {
                foreach (var refElem in refsElem.Elements("ref"))
                {
                    var refType = refElem.Attribute("type")?.Value;
                    var refId = refElem.Attribute("id")?.Value;

                    if (string.Equals(refType, "cve", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrEmpty(refId)
                        && !refId.Equals("NOCVE", StringComparison.OrdinalIgnoreCase))
                    {
                        AddUnique(cves, refId);
                    }
                }
            }

            // Fuente 2: <nvt>/<cve>CVE-2024-1234</cve> (texto plano, formato antiguo)
            foreach (var cveElem in nvtElem.Elements("cve"))
            {
                var cveText = cveElem.Value?.Trim();
                if (!string.IsNullOrEmpty(cveText) && !cveText.Equals("NOCVE", StringComparison.OrdinalIgnoreCase))
                {
                    // Puede tener múltiples CVEs separados por coma
                    foreach (var cve in cveText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (cve.StartsWith("CVE-", StringComparison.OrdinalIgnoreCase))
                            AddUnique(cves, cve);
                    }
                }
            }

            // Fuente 3: <nvt>/<tags> — buscar CVE-XXXX-XXXXX en el texto de tags
            if (cves.Count == 0)
            {
                var tags = nvtElem.Element("tags")?.Value;
                if (!string.IsNullOrEmpty(tags))
                {
                    foreach (Match m in CveFromTextRegex.Matches(tags))
                    {
                        AddUnique(cves, m.Value.ToUpperInvariant());
                    }
                }
            }
        }

        // Fuente 4: <result>/<cve>CVE-...</cve> (nivel result, no nvt)
        foreach (var cveElem in resultElem.Elements("cve"))
        {
            var cveText = cveElem.Value?.Trim();
            if (!string.IsNullOrEmpty(cveText) && !cveText.Equals("NOCVE", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var cve in cveText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (cve.StartsWith("CVE-", StringComparison.OrdinalIgnoreCase))
                        AddUnique(cves, cve);
                }
            }
        }

        // Fuente 5: Buscar en description
        if (cves.Count == 0 && !string.IsNullOrEmpty(description))
        {
            foreach (Match m in CveFromTextRegex.Matches(description))
            {
                AddUnique(cves, m.Value.ToUpperInvariant());
            }
        }

        // ── Extraer CPEs (múltiples fuentes) ──

        var cpes = new List<string>();

        if (nvtElem is not null)
        {
            // Fuente 1: <nvt>/<refs>/<ref type="cpe" id="cpe:..."/>
            var refsElem = nvtElem.Element("refs");
            if (refsElem is not null)
            {
                foreach (var refElem in refsElem.Elements("ref"))
                {
                    var refType = refElem.Attribute("type")?.Value;
                    var refId = refElem.Attribute("id")?.Value;

                    if (string.Equals(refType, "cpe", StringComparison.OrdinalIgnoreCase)
                        && !string.IsNullOrEmpty(refId)
                        && refId.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                    {
                        AddUnique(cpes, NormalizeCpe(refId));
                    }
                }
            }

            // Fuente 2: <nvt>/<cpe>cpe:2.3:a:...</cpe> (texto plano)
            foreach (var cpeElem in nvtElem.Elements("cpe"))
            {
                var cpeText = cpeElem.Value?.Trim();
                if (!string.IsNullOrEmpty(cpeText) && cpeText.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var cpe in cpeText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (cpe.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                            AddUnique(cpes, NormalizeCpe(cpe));
                    }
                }
            }

            // Fuente 3: <nvt>/<cpes>cpe1,cpe2</cpes> (texto con lista)
            var cpesElem = nvtElem.Element("cpes");
            if (cpesElem is not null)
            {
                var cpesText = cpesElem.Value?.Trim();
                if (!string.IsNullOrEmpty(cpesText))
                {
                    foreach (var cpe in cpesText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    {
                        if (cpe.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                            AddUnique(cpes, NormalizeCpe(cpe));
                    }
                }
            }

            // Fuente 4: <nvt>/<tags> — buscar cpe=cpe:2.3:... o cpe:cpe:/a:...
            if (cpes.Count == 0)
            {
                var tags = nvtElem.Element("tags")?.Value;
                if (!string.IsNullOrEmpty(tags))
                {
                    foreach (Match m in CpeFromTagsRegex.Matches(tags))
                    {
                        var cpe = m.Groups[1].Value;
                        if (cpe.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                            AddUnique(cpes, NormalizeCpe(cpe));
                    }
                }
            }
        }

        // Fuente 5: <result>/<detection>/<result>/<details>/<detail> con name="product" y value=cpe:...
        var detectionElem = resultElem.Element("detection");
        if (detectionElem is not null)
        {
            foreach (var detail in detectionElem.Descendants("detail"))
            {
                var detailName = detail.Element("name")?.Value;
                var detailValue = detail.Element("value")?.Value;
                if (string.Equals(detailName, "product", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrEmpty(detailValue)
                    && detailValue.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                {
                    AddUnique(cpes, NormalizeCpe(detailValue));
                }
            }
        }

        // Fuente 6: Buscar CPEs en description
        if (cpes.Count == 0 && !string.IsNullOrEmpty(description))
        {
            foreach (Match m in Cpe23FromTextRegex.Matches(description))
            {
                AddUnique(cpes, NormalizeCpe(m.Value));
            }
            foreach (Match m in CpeUriFromTextRegex.Matches(description))
            {
                AddUnique(cpes, NormalizeCpe(m.Value));
            }
        }

        var severityLevel = GetSeverityLevel(severity, threat);

        return new OpenVasVulnerability(
            name ?? "",
            host,
            port,
            description.Length > 500 ? description[..500] : description,
            severityLevel,
            severity,
            cves,
            cpes
        );
    }

    // ── Helpers ────────────────────────────────────────────────────────

    /// <summary>
    /// Normaliza un CPE URI format (cpe:/a:vendor:product:version) a CPE 2.3 format.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string NormalizeCpe(string cpe)
    {
        // Si ya es 2.3 format, retornar tal cual
        if (cpe.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase))
            return cpe;

        // Convertir cpe:/a:vendor:product:version → cpe:2.3:a:vendor:product:version:*:*:*:*:*:*:*
        if (cpe.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase))
        {
            var withoutPrefix = cpe[5..]; // Remover "cpe:/"
            var parts = withoutPrefix.Split(':');
            if (parts.Length >= 2)
            {
                // Rellenar con * hasta tener 11 componentes (cpe:2.3 tiene 13 partes totales con prefijo)
                var normalized = new string[11];
                Array.Fill(normalized, "*");
                for (int i = 0; i < Math.Min(parts.Length, 11); i++)
                    normalized[i] = string.IsNullOrEmpty(parts[i]) ? "*" : parts[i];

                return $"cpe:2.3:{string.Join(":", normalized)}";
            }
        }

        return cpe;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddUnique(List<string> list, string value)
    {
        if (!list.Contains(value, StringComparer.OrdinalIgnoreCase))
            list.Add(value);
    }

    /// <summary>
    /// Parsea un CPE string en sus partes (vendor, product, version).
    /// Soporta CPE 2.3 (cpe:2.3:a:vendor:product:version:...) y URI (cpe:/a:vendor:product:version).
    /// </summary>
    private static (string vendor, string product, string version) ParseCpeParts(string cpe)
    {
        try
        {
            string[] parts;

            if (cpe.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase))
            {
                // cpe:2.3:a:vendor:product:version:...
                // Indices:  0    1  2 3      4       5
                parts = cpe.Split(':');
                if (parts.Length >= 6)
                    return (parts[3], parts[4], parts[5] == "*" ? "" : parts[5]);
                if (parts.Length >= 5)
                    return (parts[3], parts[4], "");
            }
            else if (cpe.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase))
            {
                // cpe:/a:vendor:product:version
                var withoutPrefix = cpe[5..];
                parts = withoutPrefix.Split(':');
                if (parts.Length >= 3)
                    return (parts[1], parts[2], parts.Length > 3 ? parts[3] : "");
                if (parts.Length >= 2)
                    return (parts[0], parts[1], "");
            }
        }
        catch
        {
            // Silently handle malformed CPEs
        }

        return ("unknown", "unknown", "");
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void UpdateSeverityCounts(OpenVasScanResult result, string level)
    {
        switch (level)
        {
            case "Critical": result.Critical++; break;
            case "High": result.High++; break;
            case "Medium": result.Medium++; break;
            case "Low": result.Low++; break;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string GetSeverityLevel(decimal severity, string threat)
    {
        if (severity >= 9.0m) return "Critical";
        if (severity >= 7.0m) return "High";
        if (severity >= 4.0m) return "Medium";
        if (severity > 0) return "Low";

        return threat switch
        {
            "High" => "High",
            "Medium" => "Medium",
            "Low" => "Low",
            "Alarm" => "High",
            "Warning" => "Medium",
            "Note" => "Low",
            _ => "Log"
        };
    }

    /// <summary>
    /// Repara XML truncado agregando tags de cierre faltantes.
    /// </summary>
    private static string RepairXml(string xml)
    {
        if (string.IsNullOrEmpty(xml))
            return xml;

        var openTags = new Stack<string>();
        var tagPattern = @"<(/?)(\w+)[^>]*(/?)\s*>";
        var matches = Regex.Matches(xml, tagPattern);

        foreach (Match match in matches)
        {
            var isClosing = match.Groups[1].Value == "/";
            var isSelfClosing = match.Groups[3].Value == "/";
            var tagName = match.Groups[2].Value;

            if (isSelfClosing || tagName.Equals("xml", StringComparison.OrdinalIgnoreCase))
                continue;

            if (!isClosing)
                openTags.Push(tagName);
            else if (openTags.Count > 0 && openTags.Peek().Equals(tagName, StringComparison.OrdinalIgnoreCase))
                openTags.Pop();
        }

        if (openTags.Count > 0)
        {
            var sb = new System.Text.StringBuilder(xml);
            while (openTags.Count > 0)
            {
                sb.Append($"</{openTags.Pop()}>");
            }
            return sb.ToString();
        }

        return xml;
    }

    private void ParseResultsFromFragments(string xmlReport, OpenVasScanResult result)
    {
        var matches = Regex.Matches(xmlReport, @"<result\b[\s\S]*?</result>", RegexOptions.IgnoreCase);
        logger?.LogWarning("[OpenVas Parser] Fallback fragment parser: {Count} fragmentos <result>", matches.Count);

        var cpeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Match match in matches)
        {
            try
            {
                var fragment = "<root>" + match.Value + "</root>";
                var doc = XDocument.Parse(fragment);
                var resultElem = doc.Root?.Element("result");
                if (resultElem is null) continue;

                var vuln = ParseSingleResult(resultElem);
                if (vuln is null || string.IsNullOrEmpty(vuln.Name)) continue;

                UpdateSeverityCounts(result, vuln.Severity);
                foreach (var cpe in vuln.Cpes.Where(c =>
                             c.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase) ||
                             c.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase)))
                {
                    cpeSet.Add(cpe);
                }

                result.Vulnerabilities.Add(vuln);
                result.Total++;
            }
            catch
            {
                // Ignorar fragmentos rotos y continuar con los válidos.
            }
        }

        foreach (var cpe in cpeSet)
        {
            result.ExtractedCpes[cpe] = ParseCpeParts(cpe);
        }
    }
}

// ── Data Models ────────────────────────────────────────────────────────

public class OpenVasScanResult
{
    public int Total { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public List<OpenVasVulnerability> Vulnerabilities { get; set; } = [];
    public Dictionary<string, (string vendor, string product, string version)> ExtractedCpes { get; set; } = [];
}

public sealed record OpenVasVulnerability(
    string Name,
    string Host,
    string Port,
    string Description,
    string Severity,
    decimal CvssScore,
    List<string> Cves,
    List<string> Cpes
);