# 🔐 AVISO DE SEGURIDAD IMPORTANTE

## ⚠️ API KEY COMPROMETIDA DETECTADA

### Problema Encontrado
Se detectó una **API Key de Shodan real en el código fuente**:
- Ubicación: `Shodan/Program.cs`
- Clave: `ERJpmNWeYlc9FSGvJkHetGpLPAkhkjCI`

### Acciones Requeridas INMEDIATAMENTE

#### 1️⃣ REVOCAR LA CLAVE
```
1. Visita: https://account.shodan.io
2. Ve a Settings → API Keys
3. Elimina o regenera la clave comprometida
4. Crea una NUEVA clave
```

#### 2️⃣ REEMPLAZAR EN EL CÓDIGO
Actualiza `Shodan/Program.cs` línea 11:
```csharp
// ANTES (❌ COMPROMETIDO)
const string ShodanApiKey = "ERJpmNWeYlc9FSGvJkHetGpLPAkhkjCI";

// DESPUÉS (✅ SEGURO)
const string ShodanApiKey = "tu_nueva_clave_aqui";
```

#### 3️⃣ VERIFICAR EL BACKEND
En `BackEnd/appsettings.json`:
```json
{
  "ShodanSettings": {
    "ApiKey": "tu_nueva_clave_aqui"
  }
}
```

### Bug de Lógica Corregido

El validador tenía la lógica invertida:

```csharp
// ❌ INCORRECTO (Siempre entraba en el error)
if (ShodanApiKey != "ERJpmNWeYlc9FSGvJkHetGpLPAkhkjCI")

// ✅ CORRECTO (Ahora verifica correctamente)
if (ShodanApiKey == "YOUR_SHODAN_API_KEY_HERE")
```

### ✅ Cambios Realizados
- Revertí la API Key a placeholder
- Corregí la lógica del validador
- El código ahora es seguro

### 🔒 Recomendaciones de Seguridad

**NUNCA:**
- ❌ Commits API Keys reales en Git
- ❌ Pushes código con secretos
- ❌ Compartas código con claves visibles

**SIEMPRE:**
- ✅ Usa `appsettings.json` (en .gitignore)
- ✅ Usa variables de entorno
- ✅ Usa User Secrets en desarrollo
- ✅ Usa Azure Key Vault en producción

### Ejemplo Seguro de Configuración

**appsettings.json (TRACKED):**
```json
{
  "ShodanSettings": {
    "ApiKey": "REPLACE_WITH_YOUR_KEY"
  }
}
```

**appsettings.Development.json (NO TRACKED):**
```json
{
  "ShodanSettings": {
    "ApiKey": "tu_clave_real_aqui"
  }
}
```

**.gitignore:**
```
appsettings.*.json
*.local.json
user-secrets.json
```

---

**Acción requerida:** Revoca la clave `ERJpmNWeYlc9FSGvJkHetGpLPAkhkjCI` en Shodan AHORA.

