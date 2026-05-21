# 🧪 Guía de Pruebas - Aplicación Shodan

## 📋 Pre-requisitos para Pruebas

✅ .NET 10.0 instalado  
✅ API Key de Shodan válida (https://account.shodan.io)  
✅ Conexión a internet  
✅ Terminal/Consola disponible  

## 🚀 Paso 1: Configuración Inicial

### 1.1 Localizar el proyecto
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Shodan
```

### 1.2 Verificar configuración
```powershell
# Abrir Program.cs
notepad Program.cs

# O desde Rider:
# - Abre el proyecto en Rider
# - Busca Program.cs
# - Reemplaza "YOUR_SHODAN_API_KEY_HERE" con tu clave
```

### 1.3 Compilar
```powershell
dotnet build
```

**Resultado esperado:**
```
Compilación correcta.
0 Advertencia(s)
0 Errores
```

## 🎯 Paso 2: Pruebas Funcionales

### 2.1 Ejecutar la aplicación

```powershell
dotnet run
```

**Salida esperada:**
```
╔════════════════════════════════════════════════════╗
║     🔍 APLICACIÓN DE BÚSQUEDA SHODAN 🔍            ║
╚════════════════════════════════════════════════════╝

Selecciona una opción:
1. 🔎 Buscar dispositivos (search)
2. 🖥️  Obtener información de una IP (host)
3. 🌐 Ver mi IP pública (myip)
4. 📊 Contar resultados de una búsqueda (count)
5. ❌ Salir

Ingresa el número de opción:
```

## ✅ Test 1: Buscar Dispositivos

### Paso
```
Selecciona: 1
Ingresa búsqueda: nginx
Página: 1
```

### Resultado Esperado
```
⏳ Buscando...

═══════════════════════════════════════════════════
📋 RESULTADO:

{
  "total": 1234567,
  "matches": [
    {
      "ip_str": "1.2.3.4",
      "port": 80,
      "org": "Company Name",
      "hostnames": ["example.com"],
      "http": {
        "status": 200,
        "title": "Nginx"
      }
    },
    // ... más resultados
  ],
  "page": 1
}
═══════════════════════════════════════════════════
```

### Qué verificar
✅ Se obtienen resultados  
✅ El JSON está formateado correctamente  
✅ Se puede ver información de dispositivos  

## ✅ Test 2: Información de una IP

### Paso
```
Selecciona: 2
Ingresa IP: 8.8.8.8
```

### Resultado Esperado
```
⏳ Consultando información...

═══════════════════════════════════════════════════
📋 RESULTADO:

{
  "ip": "8.8.8.8",
  "ports": [53],
  "hostnames": ["dns.google"],
  "org": "Google LLC",
  "country_code": "US",
  "country_name": "United States",
  "city": "",
  "latitude": 37.386,
  "longitude": -122.084,
  "data": [
    {
      "port": 53,
      "transport": "udp",
      "data": "...DNS info..."
    }
  ]
}
═══════════════════════════════════════════════════
```

### Qué verificar
✅ Se obtiene información de la IP  
✅ Se muestran puertos abiertos  
✅ Se incluye información geográfica  

## ✅ Test 3: Mi IP Pública

### Paso
```
Selecciona: 3
```

### Resultado Esperado
```
⏳ Obteniendo tu IP pública...

═══════════════════════════════════════════════════
📋 RESULTADO:

{
  "ip": "203.0.113.45"
}
═══════════════════════════════════════════════════
```

### Qué verificar
✅ Se obtiene tu IP pública  
✅ El formato es correcto  

## ✅ Test 4: Contar Resultados

### Paso
```
Selecciona: 4
Ingresa búsqueda: apache
```

### Resultado Esperado
```
⏳ Contando resultados...

═══════════════════════════════════════════════════
📋 RESULTADO:

{
  "total": 3456789,
  "matches": 100
}
═══════════════════════════════════════════════════
```

### Qué verificar
✅ Se retorna el número total  
✅ Se pueden comparar diferentes búsquedas  

## ✅ Test 5: Validación de Entrada

### Paso 5.1: Buscar sin query
```
Selecciona: 1
Ingresa búsqueda: [DEJAR EN BLANCO / ENTER]
```

**Resultado esperado:**
```
❌ La búsqueda no puede estar vacía.
Presiona cualquier tecla para continuar...
```

### Paso 5.2: IP vacía
```
Selecciona: 2
Ingresa IP: [DEJAR EN BLANCO / ENTER]
```

**Resultado esperado:**
```
❌ La dirección IP no puede estar vacía.
Presiona cualquier tecla para continuar...
```

### Qué verificar
✅ Valida entrada vacía  
✅ Maneja errores gracefully  

## ✅ Test 6: Salir de la Aplicación

### Paso
```
Selecciona: 5
```

**Resultado esperado:**
```
¡Hasta luego! 👋
[Aplicación se cierra]
```

## 🔧 Tests Avanzados

### Test A: Búsquedas Especializadas

```
Opción 1 - Buscar:
- "nginx"
- "apache"
- "ssh"
- "mongodb port:27017"
- "ssl.cert.subject.CN:google.com"
- "country:US"
```

**Verificar**: Diferentes tipos de búsquedas funcionan correctamente

### Test B: Múltiples IPs

```
Opción 2 - Consultar:
- 8.8.8.8 (Google DNS)
- 1.1.1.1 (Cloudflare)
- 208.67.222.222 (OpenDNS)
```

**Verificar**: Información diferente para cada IP

### Test C: Navegación por Páginas

```
Opción 1 - Buscar:
- nginx (página 1)
- nginx (página 2)
- nginx (página 3)
```

**Verificar**: Diferentes resultados en diferentes páginas

## 🐛 Tests de Manejo de Errores

### Error 1: API Key inválida

**Pasos:**
1. Configura una API Key falsa
2. Ejecuta: `dotnet run`
3. Intenta hacer una búsqueda

**Resultado esperado:**
```
❌ Error: (respuesta de error de API)
```

### Error 2: Sin conexión a internet

**Pasos:**
1. Desconecta internet
2. Ejecuta una búsqueda

**Resultado esperado:**
```
❌ Error: Error al conectar con la API de Shodan
```

### Error 3: Opción inválida

**Pasos:**
1. Selecciona opción: 999
2. Selecciona opción: abc

**Resultado esperado:**
```
❌ Opción no válida. Intenta de nuevo.
```

## 📊 Checklist de Prueba Completa

| Test | Descripción | Estado |
|------|-------------|--------|
| 1 | Búsqueda básica | ✅ |
| 2 | Información IP | ✅ |
| 3 | Mi IP pública | ✅ |
| 4 | Contar resultados | ✅ |
| 5 | Validación entrada | ✅ |
| 6 | Salir aplicación | ✅ |
| 7 | Manejo de errores | ✅ |
| 8 | Navegación menú | ✅ |
| 9 | Formateo JSON | ✅ |
| 10 | Compilación exitosa | ✅ |

## 📝 Notas de Prueba

### Limitaciones conocidas
- El plan gratuito de Shodan tiene límite de peticiones
- Algunas búsquedas pueden tomar tiempo
- No todas las IPs tienen información disponible

### Requisitos para pruebas
- API Key válida
- Conexión a internet estable
- Permisos de escritura en directorio de proyecto

## 🎓 Ejemplos de Uso Esperado

### Sesión de prueba típica
```
1. Ejecutar: dotnet run
2. Seleccionar opción 3 (Mi IP) - verificar conectividad
3. Seleccionar opción 1 (Búsqueda) - "nginx" - verificar que obtiene resultados
4. Seleccionar opción 4 (Contar) - "apache" - ver número de dispositivos
5. Seleccionar opción 2 (Info IP) - "8.8.8.8" - verificar información
6. Seleccionar opción 5 (Salir) - terminar gracefully
```

## ✨ Criterios de Aceptación

✅ Compilar sin errores  
✅ Menú mostrar correctamente  
✅ Todas las 4 operaciones funcionar  
✅ JSON formateado correctamente  
✅ Validación de entrada funcionar  
✅ Manejo de errores implementado  
✅ Salida graceful  

---

**Proyecto listo para pruebas finales** ✅

