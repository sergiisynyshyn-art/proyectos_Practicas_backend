# 💻 Ejemplos de Uso - DomainRecon API

## 🐍 Python

### Requisito:
```bash
pip install requests
```

### Script Básico:
```python
import requests
import json
from datetime import datetime

BASE_URL = "http://localhost:5000"

def health_check():
    """Verificar que el servicio está activo"""
    response = requests.get(f"{BASE_URL}/api/recon/health")
    print(json.dumps(response.json(), indent=2))

def enum_subdomains(domain):
    """Enumerar subdominios de un dominio"""
    params = {"domain": domain}
    response = requests.get(f"{BASE_URL}/api/recon/enum-subdomains", params=params)
    data = response.json()
    
    print(f"\n🔍 Subdominios de {domain}:")
    print(f"   Total encontrados: {data['totalSubdomains']}")
    print(f"   Escaneado: {data['scannedAt']}")
    print(f"   Lista:")
    for subdomain in data['subdomains']:
        print(f"     - {subdomain}")

def full_recon(ip_address):
    """Reconocimiento completo"""
    payload = {
        "ipAddress": ip_address,
        "includeSubdomains": True,
        "timeoutSeconds": 60
    }
    response = requests.post(f"{BASE_URL}/api/recon/full", json=payload)
    data = response.json()
    
    print(f"\n🔄 Full Recon para {ip_address}:")
    print(f"   Total dominios: {data['totalDomains']}")
    print(f"   Total subdominios: {data['totalSubdomains']}")
    print(json.dumps(data['domainsWithSubdomains'], indent=2))

if __name__ == "__main__":
    print("=" * 50)
    print("🧪 Pruebas DomainRecon API")
    print("=" * 50)
    
    # Test 1: Health Check
    print("\n1️⃣  Health Check:")
    health_check()
    
    # Test 2: Enumerar subdominios
    print("\n2️⃣  Enumeración de subdominios:")
    enum_subdomains("google.com")
    
    # Test 3: Full Recon
    print("\n3️⃣  Full Recon:")
    full_recon("8.8.8.8")
```

---

## 🟨 JavaScript / Node.js

### Requisito:
```bash
npm install axios
```

### Script Básico:
```javascript
const axios = require('axios');

const API_BASE = 'http://localhost:5000';

async function healthCheck() {
    try {
        const response = await axios.get(`${API_BASE}/api/recon/health`);
        console.log('✅ Health:', response.data);
    } catch (error) {
        console.error('❌ Error:', error.message);
    }
}

async function enumSubdomains(domain) {
    try {
        const response = await axios.get(
            `${API_BASE}/api/recon/enum-subdomains`,
            { params: { domain } }
        );
        const data = response.data;
        
        console.log(`\n🔍 Subdominios de ${domain}:`);
        console.log(`   Total: ${data.totalSubdomains}`);
        console.log(`   Escaneado: ${data.scannedAt}`);
        data.subdomains.forEach(sub => console.log(`   - ${sub}`));
    } catch (error) {
        console.error('❌ Error:', error.message);
    }
}

async function fullRecon(ipAddress) {
    try {
        const response = await axios.post(
            `${API_BASE}/api/recon/full`,
            {
                ipAddress,
                includeSubdomains: true,
                timeoutSeconds: 60
            }
        );
        const data = response.data;
        
        console.log(`\n🔄 Full Recon para ${ipAddress}:`);
        console.log(`   Dominios: ${data.totalDomains}`);
        console.log(`   Subdominios: ${data.totalSubdomains}`);
        console.log(JSON.stringify(data.domainsWithSubdomains, null, 2));
    } catch (error) {
        console.error('❌ Error:', error.message);
    }
}

async function main() {
    console.log('=' .repeat(50));
    console.log('🧪 Pruebas DomainRecon API');
    console.log('='.repeat(50));
    
    await healthCheck();
    await enumSubdomains('google.com');
    await fullRecon('8.8.8.8');
}

main();
```

---

## 🟠 C# / .NET

### Usando HttpClient:

```csharp
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

class DomainReconClient
{
    private readonly HttpClient _client;
    private const string BaseUrl = "http://localhost:5000";

    public DomainReconClient()
    {
        _client = new HttpClient();
    }

    public async Task HealthCheckAsync()
    {
        var response = await _client.GetAsync($"{BaseUrl}/api/recon/health");
        var content = await response.Content.ReadAsStringAsync();
        var json = JsonSerializer.Parse<JsonElement>(content);
        
        Console.WriteLine("✅ Health Check:");
        Console.WriteLine(JsonSerializer.Serialize(json, new JsonSerializerOptions { WriteIndented = true }));
    }

    public async Task EnumSubdomainsAsync(string domain)
    {
        var response = await _client.GetAsync(
            $"{BaseUrl}/api/recon/enum-subdomains?domain={domain}"
        );
        var content = await response.Content.ReadAsStringAsync();
        var json = JsonSerializer.Parse<JsonElement>(content);
        
        Console.WriteLine($"\n🔍 Subdominios de {domain}:");
        var totalSubdomains = json.GetProperty("totalSubdomains").GetInt32();
        Console.WriteLine($"   Total: {totalSubdomains}");
        
        var subdomains = json.GetProperty("subdomains");
        foreach (var subdomain in subdomains.EnumerateArray())
        {
            Console.WriteLine($"   - {subdomain.GetString()}");
        }
    }

    public async Task FullReconAsync(string ipAddress)
    {
        var payload = new
        {
            ipAddress,
            includeSubdomains = true,
            timeoutSeconds = 60
        };
        
        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        
        var response = await _client.PostAsync($"{BaseUrl}/api/recon/full", content);
        var responseContent = await response.Content.ReadAsStringAsync();
        var responseJson = JsonSerializer.Parse<JsonElement>(responseContent);
        
        Console.WriteLine($"\n🔄 Full Recon para {ipAddress}:");
        Console.WriteLine(JsonSerializer.Serialize(responseJson, new JsonSerializerOptions { WriteIndented = true }));
    }

    static async Task Main(string[] args)
    {
        var client = new DomainReconClient();
        
        Console.WriteLine("=" + new string('=', 49));
        Console.WriteLine("🧪 Pruebas DomainRecon API");
        Console.WriteLine("=" + new string('=', 49));
        
        await client.HealthCheckAsync();
        await client.EnumSubdomainsAsync("google.com");
        await client.FullReconAsync("8.8.8.8");
    }
}
```

---

## 🔴 Ruby

### Script Básico:
```ruby
require 'net/http'
require 'json'
require 'uri'

class DomainReconClient
  BASE_URL = 'http://localhost:5000'
  
  def health_check
    uri = URI("#{BASE_URL}/api/recon/health")
    response = Net::HTTP.get_response(uri)
    data = JSON.parse(response.body)
    
    puts "✅ Health Check:"
    puts JSON.pretty_generate(data)
  end
  
  def enum_subdomains(domain)
    uri = URI("#{BASE_URL}/api/recon/enum-subdomains?domain=#{domain}")
    response = Net::HTTP.get_response(uri)
    data = JSON.parse(response.body)
    
    puts "\n🔍 Subdominios de #{domain}:"
    puts "   Total: #{data['totalSubdomains']}"
    puts "   Escaneado: #{data['scannedAt']}"
    data['subdomains'].each do |subdomain|
      puts "   - #{subdomain}"
    end
  end
  
  def full_recon(ip_address)
    uri = URI("#{BASE_URL}/api/recon/full")
    http = Net::HTTP.new(uri.host, uri.port)
    request = Net::HTTP::Post.new(uri.path, {'Content-Type' => 'application/json'})
    request.body = JSON.generate({
      ipAddress: ip_address,
      includeSubdomains: true,
      timeoutSeconds: 60
    })
    
    response = http.request(request)
    data = JSON.parse(response.body)
    
    puts "\n🔄 Full Recon para #{ip_address}:"
    puts JSON.pretty_generate(data)
  end
end

client = DomainReconClient.new
puts "=" * 50
puts "🧪 Pruebas DomainRecon API"
puts "=" * 50

client.health_check
client.enum_subdomains('google.com')
client.full_recon('8.8.8.8')
```

---

## 🦀 Rust

### Usando reqwest:

```rust
use reqwest::Client;
use serde::{Deserialize, Serialize};

#[derive(Serialize, Deserialize, Debug)]
struct HealthResponse {
    status: String,
    timestamp: String,
}

#[derive(Serialize, Deserialize, Debug)]
struct SubdomainResponse {
    domain: String,
    subdomains: Vec<String>,
    #[serde(rename = "totalSubdomains")]
    total_subdomains: u32,
}

#[derive(Serialize, Deserialize, Debug)]
struct ReconRequest {
    #[serde(rename = "ipAddress")]
    ip_address: String,
    #[serde(rename = "includeSubdomains")]
    include_subdomains: bool,
    #[serde(rename = "timeoutSeconds")]
    timeout_seconds: u32,
}

#[tokio::main]
async fn main() -> Result<(), Box<dyn std::error::Error>> {
    let client = Client::new();
    let base_url = "http://localhost:5000";

    // Health Check
    let health: HealthResponse = client
        .get(&format!("{}/api/recon/health", base_url))
        .send()
        .await?
        .json()
        .await?;
    
    println!("✅ Health Check: {:#?}", health);

    // Enum Subdomains
    let subdomains: SubdomainResponse = client
        .get(&format!("{}/api/recon/enum-subdomains", base_url))
        .query(&[("domain", "google.com")])
        .send()
        .await?
        .json()
        .await?;
    
    println!("\n🔍 Subdomains: {:#?}", subdomains);

    // Full Recon
    let recon_req = ReconRequest {
        ip_address: "8.8.8.8".to_string(),
        include_subdomains: true,
        timeout_seconds: 60,
    };

    let response = client
        .post(&format!("{}/api/recon/full", base_url))
        .json(&recon_req)
        .send()
        .await?;

    println!("\n🔄 Full Recon: {:#?}", response.text().await?);

    Ok(())
}
```

---

## 🐚 Bash / Shell

```bash
#!/bin/bash

API_BASE="http://localhost:5000"

# Health Check
echo "✅ Health Check:"
curl -s "$API_BASE/api/recon/health" | jq .

# Enum Subdomains
echo -e "\n🔍 Enumerar Subdominios:"
curl -s "$API_BASE/api/recon/enum-subdomains?domain=google.com" | jq .

# Full Recon
echo -e "\n🔄 Full Recon:"
curl -s -X POST "$API_BASE/api/recon/full" \
  -H "Content-Type: application/json" \
  -d '{
    "ipAddress": "8.8.8.8",
    "includeSubdomains": true,
    "timeoutSeconds": 60
  }' | jq .
```

---

## 📊 Java

### Usando OkHttp:

```java
import okhttp3.*;
import com.google.gson.*;
import java.io.IOException;

public class DomainReconClient {
    private static final String BASE_URL = "http://localhost:5000";
    private static final OkHttpClient client = new OkHttpClient();
    
    public static void healthCheck() throws IOException {
        Request request = new Request.Builder()
            .url(BASE_URL + "/api/recon/health")
            .build();
        
        try (Response response = client.newCall(request).execute()) {
            String json = response.body().string();
            JsonElement element = JsonParser.parseString(json);
            System.out.println("✅ Health Check:");
            System.out.println(new GsonBuilder().setPrettyPrinting().create().toJson(element));
        }
    }
    
    public static void enumSubdomains(String domain) throws IOException {
        Request request = new Request.Builder()
            .url(BASE_URL + "/api/recon/enum-subdomains?domain=" + domain)
            .build();
        
        try (Response response = client.newCall(request).execute()) {
            String json = response.body().string();
            JsonElement element = JsonParser.parseString(json);
            System.out.println("\n🔍 Subdomains:");
            System.out.println(new GsonBuilder().setPrettyPrinting().create().toJson(element));
        }
    }
    
    public static void main(String[] args) throws IOException {
        System.out.println("🧪 Pruebas DomainRecon API");
        System.out.println("=".repeat(50));
        
        healthCheck();
        enumSubdomains("google.com");
    }
}
```

---

## 📌 Golang

```go
package main

import (
    "fmt"
    "io"
    "net/http"
    "bytes"
    "encoding/json"
)

const ApiBase = "http://localhost:5000"

func healthCheck() {
    resp, _ := http.Get(ApiBase + "/api/recon/health")
    defer resp.Body.Close()
    body, _ := io.ReadAll(resp.Body)
    
    var result map[string]interface{}
    json.Unmarshal(body, &result)
    
    fmt.Println("✅ Health Check:")
    fmt.Println(result)
}

func enumSubdomains(domain string) {
    resp, _ := http.Get(ApiBase + "/api/recon/enum-subdomains?domain=" + domain)
    defer resp.Body.Close()
    body, _ := io.ReadAll(resp.Body)
    
    var result map[string]interface{}
    json.Unmarshal(body, &result)
    
    fmt.Printf("\n🔍 Subdomains of %s:\n", domain)
    fmt.Println(result)
}

func fullRecon(ipAddress string) {
    payload := map[string]interface{}{
        "ipAddress":          ipAddress,
        "includeSubdomains":  true,
        "timeoutSeconds":     60,
    }
    
    jsonData, _ := json.Marshal(payload)
    resp, _ := http.Post(
        ApiBase+"/api/recon/full",
        "application/json",
        bytes.NewBuffer(jsonData),
    )
    defer resp.Body.Close()
    body, _ := io.ReadAll(resp.Body)
    
    var result map[string]interface{}
    json.Unmarshal(body, &result)
    
    fmt.Printf("\n🔄 Full Recon for %s:\n", ipAddress)
    fmt.Println(result)
}

func main() {
    fmt.Println("🧪 Pruebas DomainRecon API")
    fmt.Println(bytes.Repeat([]byte("="), 50))
    
    healthCheck()
    enumSubdomains("google.com")
    fullRecon("8.8.8.8")
}
```

---

## 📝 PHP

```php
<?php

const API_BASE = 'http://localhost:5000';

function healthCheck() {
    $url = API_BASE . '/api/recon/health';
    $response = json_decode(file_get_contents($url), true);
    
    echo "✅ Health Check:\n";
    echo json_encode($response, JSON_PRETTY_PRINT) . "\n";
}

function enumSubdomains($domain) {
    $url = API_BASE . '/api/recon/enum-subdomains?domain=' . $domain;
    $response = json_decode(file_get_contents($url), true);
    
    echo "\n🔍 Subdominios de $domain:\n";
    echo "Total: " . $response['totalSubdomains'] . "\n";
    foreach ($response['subdomains'] as $subdomain) {
        echo "  - $subdomain\n";
    }
}

function fullRecon($ipAddress) {
    $url = API_BASE . '/api/recon/full';
    $data = json_encode([
        'ipAddress' => $ipAddress,
        'includeSubdomains' => true,
        'timeoutSeconds' => 60
    ]);
    
    $context = stream_context_create([
        'http' => [
            'method' => 'POST',
            'header' => 'Content-Type: application/json',
            'content' => $data
        ]
    ]);
    
    $response = json_decode(file_get_contents($url, false, $context), true);
    
    echo "\n🔄 Full Recon para $ipAddress:\n";
    echo json_encode($response, JSON_PRETTY_PRINT) . "\n";
}

echo "🧪 Pruebas DomainRecon API\n";
echo str_repeat("=", 50) . "\n";

healthCheck();
enumSubdomains('google.com');
fullRecon('8.8.8.8');

?>
```

---

**¡Puedes usar DomainRecon con tu lenguaje favorito! 🎉**

