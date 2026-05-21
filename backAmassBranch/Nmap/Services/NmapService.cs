using System.Diagnostics;
using System.Xml.Linq;
using Nmap.Models;

namespace Nmap.Services;

public interface INmapService
{
    Task<NmapScanResult> ScanAsync(string target, string scanType = "normal", string? ports = null, bool detectOS = false, bool detectServices = true, int timeoutMinutes = 10);
}

public class NmapService : INmapService
{
    private readonly ILogger<NmapService> _logger;
    private const string NmapCommand = "nmap";

    public NmapService(ILogger<NmapService> logger)
    {
        _logger = logger;
    }

    public async Task<NmapScanResult> ScanAsync(string target, string scanType = "normal", string? ports = null, bool detectOS = false, bool detectServices = true, int timeoutMinutes = 10)
    {
        var scanResult = new NmapScanResult
        {
            Id = Guid.NewGuid(),
            Target = target,
            Status = "running"
        };

        try
        {
            // Validar target
            if (string.IsNullOrWhiteSpace(target))
            {
                scanResult.Status = "failed";
                scanResult.ErrorMessage = "Target cannot be empty";
                return scanResult;
            }

            scanResult.TargetType = IsIpAddress(target) ? "IP" : "Domain";

            // Construir argumentos de nmap
            var arguments = BuildNmapArguments(target, scanType, ports, detectOS, detectServices);

            // Ejecutar nmap
            var result = await ExecuteNmapAsync(arguments, timeoutMinutes);

            if (!string.IsNullOrEmpty(result.ErrorOutput))
            {
                scanResult.Status = "failed";
                scanResult.ErrorMessage = result.ErrorOutput;
                _logger.LogError($"Nmap execution error: {result.ErrorOutput}");
                return scanResult;
            }

            // Parsear resultados si es XML
            if (result.OutputFormat == "xml")
            {
                ParseNmapXmlOutput(result.Output, scanResult);
            }
            else
            {
                ParseNmapTextOutput(result.Output, scanResult);
            }

            scanResult.Status = "completed";
            scanResult.TotalHostsDiscovered = scanResult.DiscoveredHosts.Count;
            _logger.LogInformation($"Nmap scan completed for {target}. Found {scanResult.TotalHostsDiscovered} hosts");
        }
        catch (Exception ex)
        {
            scanResult.Status = "failed";
            scanResult.ErrorMessage = $"Scan failed: {ex.Message}";
            _logger.LogError($"Exception during nmap scan: {ex.Message}");
        }

        return scanResult;
    }

    private string BuildNmapArguments(string target, string scanType, string? ports, bool detectOS, bool detectServices)
    {
        var args = new List<string>();

        // Agregar tipo de scan
        args.Add(GetScanTypeArgument(scanType));

        // Agregar puertos si se especifica
        if (!string.IsNullOrEmpty(ports))
        {
            args.Add($"-p {ports}");
        }

        // Detección de OS
        if (detectOS)
        {
            args.Add("-O");
        }

        // Detección de servicios
        if (detectServices)
        {
            args.Add("-sV");
        }

        // Salida en XML para mejor parsing
        args.Add("-oX -");

        // Agregar target al final
        args.Add(target);

        return string.Join(" ", args);
    }

    private string GetScanTypeArgument(string scanType)
    {
        return scanType.ToLower() switch
        {
            "aggressive" => "-A",
            "normal" => "-sS",
            "light" => "-sn",
            "intense" => "-T4 -A",
            _ => "-sS"
        };
    }

    private async Task<NmapExecutionResult> ExecuteNmapAsync(string arguments, int timeoutMinutes)
    {
        var result = new NmapExecutionResult();
        var timeout = TimeSpan.FromMinutes(timeoutMinutes);

        try
        {
            var processInfo = new ProcessStartInfo
            {
                FileName = NmapCommand,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = Process.Start(processInfo))
            {
                if (process == null)
                {
                    result.ErrorOutput = "Failed to start nmap process";
                    return result;
                }

                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                // Esperar a que termine el proceso o se agote el timeout
                if (!process.WaitForExit((int)timeout.TotalMilliseconds))
                {
                    process.Kill();
                    result.ErrorOutput = "Nmap scan timeout exceeded";
                    return result;
                }

                // Esperar a que terminen las lecturas de salida
                Task.WaitAll(outputTask, errorTask);

                result.Output = outputTask.Result;
                result.ErrorOutput = errorTask.Result;
                result.OutputFormat = arguments.Contains("-oX") ? "xml" : "text";
            }
        }
        catch (Exception ex)
        {
            result.ErrorOutput = $"Process execution error: {ex.Message}";
        }

        return result;
    }

    private void ParseNmapXmlOutput(string xmlOutput, NmapScanResult scanResult)
    {
        try
        {
            var doc = XDocument.Parse(xmlOutput);
            var hosts = doc.Descendants("host");

            foreach (var host in hosts)
            {
                var discoveredHost = new DiscoveredHost();

                // Obtener IP
                var ipElement = host.Descendants("address")
                    .FirstOrDefault(a => a.Attribute("addrtype")?.Value == "ipv4");
                if (ipElement != null)
                {
                    discoveredHost.IpAddress = ipElement.Attribute("addr")?.Value ?? "";
                }

                // Obtener Hostname
                var hostnameElement = host.Descendants("hostname").FirstOrDefault();
                if (hostnameElement != null)
                {
                    discoveredHost.Hostname = hostnameElement.Attribute("name")?.Value;
                }

                // Obtener estado del host
                var statusElement = host.Element("status");
                if (statusElement != null)
                {
                    discoveredHost.Status = statusElement.Attribute("state")?.Value ?? "unknown";
                }

                // Obtener puertos abiertos
                var ports = host.Descendants("port").Where(p => p.Element("state")?.Attribute("state")?.Value == "open");
                foreach (var port in ports)
                {
                    var portNumber = int.TryParse(port.Attribute("portid")?.Value, out var num) ? num : 0;
                    var protocol = port.Attribute("protocol")?.Value ?? "tcp";
                    var state = port.Element("state")?.Attribute("state")?.Value ?? "open";
                    var service = port.Element("service")?.Attribute("name")?.Value;

                    discoveredHost.OpenPorts.Add(new DiscoveredPort
                    {
                        Port = portNumber,
                        Protocol = protocol,
                        State = state,
                        Service = service
                    });
                }

                // Obtener detección de OS
                var osElements = host.Descendants("osmatch");
                foreach (var osMatch in osElements.Take(3)) // Tomar los 3 mejores matches
                {
                    var osName = osMatch.Attribute("name")?.Value;
                    if (!string.IsNullOrEmpty(osName))
                    {
                        discoveredHost.OsGuess.Add(osName);
                    }
                }

                if (!string.IsNullOrEmpty(discoveredHost.IpAddress))
                {
                    scanResult.DiscoveredHosts.Add(discoveredHost);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error parsing XML output: {ex.Message}");
        }
    }

    private void ParseNmapTextOutput(string textOutput, NmapScanResult scanResult)
    {
        try
        {
            var lines = textOutput.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            var currentHost = new DiscoveredHost();
            var hostProcessing = false;

            foreach (var line in lines)
            {
                // Detectar inicio de nuevo host
                if (line.Contains("Nmap scan report for") || line.Contains("Starting Nmap"))
                {
                    if (!string.IsNullOrEmpty(currentHost.IpAddress))
                    {
                        scanResult.DiscoveredHosts.Add(currentHost);
                    }
                    currentHost = new DiscoveredHost();

                    // Extraer IP
                    var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length > 0)
                    {
                        var lastPart = parts.Last();
                        if (IsIpAddress(lastPart))
                        {
                            currentHost.IpAddress = lastPart;
                            hostProcessing = true;
                        }
                    }
                }

                // Detectar puertos abiertos
                if (hostProcessing && line.Contains("open") && line.Contains("/"))
                {
                    var portMatch = System.Text.RegularExpressions.Regex.Match(line, @"^(\d+)/(tcp|udp)\s+(\w+)\s+(.*)$");
                    if (portMatch.Success)
                    {
                        currentHost.OpenPorts.Add(new DiscoveredPort
                        {
                            Port = int.Parse(portMatch.Groups[1].Value),
                            Protocol = portMatch.Groups[2].Value,
                            State = portMatch.Groups[3].Value,
                            Service = portMatch.Groups[4].Value
                        });
                    }
                }
            }

            // Agregar último host
            if (!string.IsNullOrEmpty(currentHost.IpAddress))
            {
                scanResult.DiscoveredHosts.Add(currentHost);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error parsing text output: {ex.Message}");
        }
    }

    private bool IsIpAddress(string input)
    {
        return System.Net.IPAddress.TryParse(input, out _);
    }

    private class NmapExecutionResult
    {
        public string Output { get; set; } = string.Empty;
        public string ErrorOutput { get; set; } = string.Empty;
        public string OutputFormat { get; set; } = "text";
    }
}

