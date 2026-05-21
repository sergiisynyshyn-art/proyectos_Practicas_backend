namespace OpenVas.models;

  public class NmapApiResponse
    {
        public Guid Id { get; set; }
        public string? Target { get; set; }
        public string? TargetType { get; set; }
        public string? Status { get; set; }
        public string? ErrorMessage { get; set; }
        public int TotalHostsDiscovered { get; set; }
        public List<NmapApiHost>? DiscoveredHosts { get; set; }
    }

  public class NmapApiHost
    {
        public string? IpAddress { get; set; }
        public string? Hostname { get; set; }
        public string? Status { get; set; }
        public List<NmapApiPort>? OpenPorts { get; set; }
    }

  public class NmapApiPort
    {
        public int Port { get; set; }
        public string? Protocol { get; set; }
        public string? State { get; set; }
        public string? Service { get; set; }
    }

  public class HttpxApiResponse
    {
        public string? Url { get; set; }
        public string? Title { get; set; }
        public string? Webserver { get; set; }
        public int StatusCode { get; set; }
        public List<string>? Technologies { get; set; }
        public string? Host { get; set; }
        public string? Port { get; set; }
    }