# 📚 Ejemplos de Búsquedas en Shodan

## 🎓 Búsquedas Básicas

### Por tipo de servidor
```
nginx
apache
iis
caddy
lighttpd
```

### Por puerto
```
port:80
port:443
port:22
port:3306
port:5432
port:27017
port:6379
```

### Por protocolo/servicio
```
ssh
ftp
http
https
ssh-2.0
smtp
pop3
imap
```

## 🌍 Búsquedas Geográficas

### Por país
```
country:US          # Estados Unidos
country:MX          # México
country:ES          # España
country:DE          # Alemania
country:JP          # Japón
country:CN          # China
country:BR          # Brasil
```

### Por ubicación específica
```
city:Mexico
city:Madrid
city:Tokyo
city:"New York"
```

## 🏢 Búsquedas por Organización

```
org:Google
org:Microsoft
org:Amazon
org:"Cloud Flare"
org:"Facebook Inc"
org:Tesla
```

## 🛡️ Búsquedas de Seguridad

### Certificados SSL
```
ssl.cert.subject.CN:example.com
ssl.cert.subject.O:MyCompany
ssl.cert.issuer.O:"Let's Encrypt"
```

### Información de servidor
```
product:Apache
product:"IIS"
product:Nginx
product:OpenSSH
```

### Vulnerabilidades
```
vuln:CVE-2021-1234
shellshock
heartbleed
struts2
```

## 🔍 Búsquedas Avanzadas

### HTTP Status
```
http.status:200
http.status:404
http.status:500
http.status:403
```

### Headers HTTP
```
http.title:"Nexus"
http.html:"Apache"
http.component:"jQuery"
```

### Bases de datos expuestas
```
port:27017 mongo
port:6379 redis
port:5432 postgres
port:3306 mysql
port:9200 elasticsearch
```

## 🚨 Combinaciones Poderosas

### Servidores SSH abiertos por país
```
ssh country:US
ssh country:BR
ssh country:ES
```

### Servidores web vulnerables
```
apache port:80 country:MX
nginx http.status:500 country:US
iis port:443 country:ES
```

### Bases de datos abiertas
```
mongodb port:27017
elasticsearch port:9200
redis port:6379
mysql port:3306
```

### Cámaras IP
```
product:hikvision
product:dahua
product:axis
product:"ip camera"
```

### Dispositivos IoT
```
product:"Arduino"
product:"RaspberryPi"
product:"esp32"
```

## 💼 Casos de Uso Profesionales

### Auditoría de tu propia infraestructura
```
org:"Mi Empresa"
org:"Mi Empresa" ssh
org:"Mi Empresa" port:3306
org:"Mi Empresa" ssl.cert
```

### Análisis de competencia
```
org:"Nombre Competidor"
domain:competidor.com
ssl.cert.subject.CN:competidor.com
```

### Búsqueda de proveedores
```
product:"Apache" org:"ISP"
port:80 org:"Hosting Company"
```

### Investigación de amenazas
```
product:"vulnerability" port:8080
http.title:"login" country:BR
```

## ⚡ Filtros útiles

| Filtro | Ejemplo | Descripción |
|--------|---------|------------|
| `country` | country:US | Filtra por país |
| `city` | city:Madrid | Filtra por ciudad |
| `org` | org:Google | Filtra por organización |
| `port` | port:443 | Filtra por puerto |
| `product` | product:nginx | Filtra por producto |
| `http.status` | http.status:200 | Filtra por código HTTP |
| `ssl.cert` | ssl.cert.subject.CN | Información de certificados |
| `domain` | domain:example.com | Búsqueda por dominio |
| `hostname` | hostname:*.example.com | Búsqueda por hostname |
| `vuln` | vuln:CVE-2021 | Búsqueda por vulnerabilidades |

## 🎯 Ejemplos Completos por Escenario

### Escenario 1: Buscar servidores web en tu país
```
http port:80,443 country:MX
```

### Escenario 2: Encontrar bases de datos MongoDB expuestas
```
mongodb port:27017 country:US
```

### Escenario 3: Identificar servidores Apache vulnerables
```
product:Apache http.status:500 country:ES
```

### Escenario 4: Búsqueda de proxies abiertos
```
port:8080 "proxy"
```

### Escenario 5: Encontrar paneles de administración
```
http.title:admin port:80 country:MX
```

## 🚫 Búsquedas para NO hacer (Ilegales/Unéticas)

❌ Acceder sin autorización a sistemas  
❌ Explotar vulnerabilidades conocidas  
❌ Usar información para ataques  
❌ Recopilar datos personales  
❌ Participar en botnets  

## ✅ Uso Responsable

✅ Auditar tu propia infraestructura  
✅ Investigación de seguridad autorizada  
✅ Análisis de amenazas  
✅ Inteligencia competitiva legal  
✅ Investigación académica  

---

**Recuerda**: Shodan es una herramienta poderosa. Úsala responsablemente y solo en sistemas que tienes autorización de examinar.

