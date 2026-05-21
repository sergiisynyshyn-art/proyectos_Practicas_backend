# 📋 INSTRUCCIONES PARA LOS PRÓXIMOS PASOS

## 🎯 Objetivo Actual: Validar e Integrar DNSX en Producción

---

## ✅ PASO 1: Verificar Documentación (AHORA)

Leer en este orden:
```bash
1. DNSX_TESTING_GUIDE.md
   └─ Guía paso a paso para QA
   └─ 8 test cases completos
   └─ Cómo verificar que todo funciona

2. resumen-implementacion-dnsx.md
   └─ Detalles técnicos
   └─ Cambios específicos en código

3. CONCLUSION_DNSX_IMPLEMENTATION.md
   └─ Visión completa del proyecto
   └─ Todos los detalles

4. README_DNSX_IMPLEMENTATION.md
   └─ Quick reference
   └─ Ubicación de archivos
```

**Tiempo estimado:** 30 minutos

---

## 🗄️ PASO 2: Aplicar Migración a Base de Datos (Día 1)

### Opción A: Con Entity Framework Core
```bash
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd

# Aplicar migración
dotnet ef database update

# Verificar
dotnet ef migrations list
```

### Opción B: SQL Directo (PostgreSQL)
```sql
-- Conectar a base de datos
psql -U practicas -d jorge -h 10.30.0.2 -p 5434

-- Ejecutar
ALTER TABLE escaneos_pendiente 
ADD COLUMN resultado_dnsx LONGTEXT NULL;

-- Verificar
\d escaneos_pendiente
```

**Validación esperada:**
```
Column Name: resultado_dnsx
Type: TEXT (o LONGTEXT)
Nullable: YES
```

**Tiempo estimado:** 5 minutos

---

## 🚀 PASO 3: Desplegar Backend (Día 1-2)

### En Desarrollo/Test
```bash
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd

# Compilar
dotnet build -c Release

# Ejecutar
dotnet run

# Verificar logs
# Debería ver: "═══ ScanQueueProcessor iniciado ═══"
```

### En Producción
```bash
# 1. Compilar release
dotnet publish -c Release -o ./publish

# 2. Detener servicio anterior
Stop-Service -Name "BackendScanService"

# 3. Copiar archivos
Copy-Item -Recurse ./publish/* -Destination "C:\App\Backend\"

# 4. Iniciar nuevamente
Start-Service -Name "BackendScanService"

# 5. Verificar logs
Get-Content "C:\App\Backend\logs\*.log" -Tail 20
```

**Tiempo estimado:** 15-30 minutos

---

## 🔍 PASO 4: Verificar DnsX Disponible (Crítico)

```bash
# Test de conectividad
curl http://65.21.193.31:5400/api/dnsx/health

# Resultado esperado
HTTP/1.1 200 OK
{ "status": "running" }

# Si falla, contactar a DevOps
```

**Tiempo estimado:** 5 minutos

---

## 🧪 PASO 5: Ejecutar Tests (Día 2-3)

Seguir guía: `DNSX_TESTING_GUIDE.md`

### Test 1: Compilación
```bash
dotnet build -c Debug
# ✓ Debe completar sin errores
```

### Test 2: Base de Datos
```bash
psql -U practicas -d jorge -h 10.30.0.2 -p 5434
SELECT column_name FROM information_schema.columns 
WHERE table_name = 'escaneos_pendiente' 
AND column_name = 'resultado_dnsx';
# ✓ Debe retornar 1 resultado
```

### Test 3: API Test
```bash
POST http://localhost:5100/api/scans
{
  "nombre": "Test DNSX",
  "targets": [{ "host": "google.com", "discovery": true }]
}
# ✓ Debe crear escaneo

GET http://localhost:5100/api/escaneos-pendientes/{id}
# ✓ Debe mostrar faseActual = "dnsx" cuando corresponda
```

### Test 4: Verificar Datos
```sql
SELECT 
  id, 
  estado, 
  fase_actual,
  resultado_dnsx
FROM escaneos_pendiente 
WHERE estado = 'completado'
ORDER BY fecha_fin DESC 
LIMIT 1;
# ✓ resultado_dnsx debe tener JSON con registros DNS
```

### Test 5-8: Ver guía completa
- Test 5: Verificar progreso (30% en DNSX)
- Test 6: Verificar datos en Frontend
- Test 7: Casos especiales (dominio inválido, etc.)
- Test 8: DNSX falla (no crítico)

**Tiempo estimado:** 1-2 horas

---

## ✅ PASO 6: Validar Datos (Día 3-4)

### Checklist de Validación

```
□ Columna resultado_dnsx existe en BD
□ Datos se guardan correctamente
□ Formato JSON es válido
□ Frontend recibe los datos
□ Progreso muestra 30% en fase DNSX
□ DNSX falla sin romper pipeline
□ Siguientes fases funcionan normalmente
```

### Validación de Datos de Ejemplo

```json
ESPERADO EN resultado_dnsx:
{
  "results": [
    {
      "domain": "google.com",
      "records": [
        {
          "type": "A",
          "value": "142.251.214.138",
          "ttl": 3600
        },
        {
          "type": "MX",
          "value": "aspmx.l.google.com",
          "ttl": 3600
        }
      ],
      "success": true,
      "message": null
    }
  ],
  "executedAt": "2026-03-19T12:34:56Z",
  "executionTimeSeconds": 1.234
}
```

**Tiempo estimado:** 30 minutos - 1 hora

---

## 🔄 PASO 7: Code Review (Día 4-5)

### Checklist de Review

```
CÓDIGO:
□ Convenciones C# seguidas
□ Nombres descriptivos
□ Comments explicativos
□ Sin dead code
□ Error handling completo

TESTS:
□ Unit tests si aplican
□ Integration tests funcionales
□ Edge cases cubiertos

DOCUMENTACIÓN:
□ Comentarios en código
□ README actualizado
□ API documentation
□ Troubleshooting guide

PERFORMANCE:
□ Async/await correcto
□ No hay bloqueos
□ Timeouts razonables
□ Escalable
```

**Tiempo estimado:** 1 hora

---

## 🔀 PASO 8: Hacer Merge a Dev (Día 5)

**IMPORTANTE: Solo después que QA apruebe**

```bash
# 1. Asegurarse de estar en rama correcta
git branch
# Debe mostrar: * feature/dnsx-ptr-resolver

# 2. Cambiar a dev
git checkout dev

# 3. Hacer merge
git merge feature/dnsx-ptr-resolver

# 4. Resolver conflictos si hay (unlikely)
# git status (para ver conflictos)
# Editar archivos conflictivos
# git add .
# git commit -m "merge: resolver conflictos"

# 5. Push a remoto
git push origin dev

# 6. Verificar
git log --oneline -5
```

**Resultado esperado:**
```
✓ feature/dnsx-ptr-resolver merged a dev
✓ Todos los commits en historial
✓ Cambios en dev apuntan a código backend actualizado
```

**Tiempo estimado:** 15 minutos

---

## 📝 PASO 9: Documentación Final (Día 5-6)

Después que todo funcione:

1. **Crear carpeta de documentación**
```bash
mkdir C:\Users\serhii.synyshyn\RiderProjects\backDNSX\Documentation\
```

2. **Mover documentos**
```bash
# Copiar o mover documentos generados
# DNSX_TESTING_GUIDE.md
# resumen-implementacion-dnsx.md
# CONCLUSION_DNSX_IMPLEMENTATION.md
# README_DNSX_IMPLEMENTATION.md
```

3. **Agregar a wiki del equipo**
- Descripción de qué es DNSX
- Cómo funciona en el pipeline
- Qué datos se capturan
- Cómo resolver problemas

4. **Commit final**
```bash
git add Documentation/
git commit -m "docs: agregar documentación final de DNSX"
git push origin dev
```

**Tiempo estimado:** 1 hora

---

## 📞 PASO 10: Monitoreo (Día 7+)

### Monitorear en Producción

```bash
# Ver logs
Get-Content C:\App\Backend\logs\*.log -Tail 100 | 
  Select-String "DnsX|DNSX|Fase 2"

# Verificar performance
# - Tiempo de ejecución de DNSX
# - Tasa de éxito/fallo
# - Datos guardados correctamente

# Alertas
# Si ves muchos: "[Fase 2] DnsX falló (no crítico)"
#   └─ Revisar estado del servicio DnsX
#   └─ Verificar conectividad red
#   └─ Aumentar timeout si es necesario
```

### SLAs/KPIs

```
OBJETIVO:
□ 95%+ de escaneos completan sin errores
□ <2 segundos promedio en fase DNSX
□ 0 breaking changes en pipeline
□ 100% de datos guardados correctamente
```

**Tiempo estimado:** Continuo (5 minutos/día)

---

## 🎯 CRONOGRAMA SUGERIDO

| Día | Actividad | Tiempo |
|-----|-----------|--------|
| **Día 1** | Leer docs + Aplicar migración | 45 min |
| **Día 2** | Desplegar + Tests 1-3 | 1.5 h |
| **Día 3** | Tests 4-8 + Validar datos | 2 h |
| **Día 4** | Code review | 1 h |
| **Día 5** | Merge a dev + Docs finales | 1.5 h |
| **Día 6+** | Monitoreo | Continuo |

**Total:** ~8 horas de trabajo

---

## ⚠️ CHECKLIST PRE-PRODUCCIÓN

Antes de hacer merge a dev:

- [ ] Todas pruebas pasadas
- [ ] Datos validados en BD
- [ ] Frontend recibe resultado_dnsx
- [ ] Progreso muestra 30% en DNSX
- [ ] Fallo de DNSX no rompe pipeline
- [ ] Logs claros sin errores críticos
- [ ] Documentación actualizada
- [ ] Code review aprobado
- [ ] Performance dentro de SLA
- [ ] Rollback plan definido (si es necesario)

---

## 🆘 TROUBLESHOOTING RÁPIDO

| Problema | Solución | Documentación |
|----------|----------|----------------|
| BD: Columna no existe | `dotnet ef database update` | DNSX_TESTING_GUIDE.md |
| DnsX: 404 | Verificar URL en appsettings.json | CONCLUSION.md |
| DnsX: Timeout | Aumentar timeout en ScanOrchestratorService | DNSX_TESTING_GUIDE.md |
| Datos no se guardan | Revisar migración + conexión BD | resumen-implementacion.md |
| Frontend: No ve resultado_dnsx | Verificar que Backend está actualizado | README_DNSX_IMPLEMENTATION.md |

---

## 📚 REFERENCIAS RÁPIDAS

```
Documentación:
├─ DNSX_TESTING_GUIDE.md ...................... Cómo testear
├─ resumen-implementacion-dnsx.md ............ Detalles técnicos
├─ CONCLUSION_DNSX_IMPLEMENTATION.md ........ Visión completa
└─ README_DNSX_IMPLEMENTATION.md ............ Quick reference

Código:
├─ BackEnd/Services/ScanOrchestratorService.cs .. CallDnsxAsync()
├─ BackEnd/Services/ScanQueueProcessor.cs ....... Fase 2 DNSX
├─ BackEnd/Models/EscaneoPendiente.cs ........... ResultadoDnsx
└─ BackEnd/appsettings.json .................... Config DnsX

Base de Datos:
├─ BackEnd/Migrations/20260319120000_* .... Migración
└─ AppDbContextModelSnapshot.cs ............. Snapshot BD
```

---

## ✨ ÉXITO

Si llegaste hasta aquí y completaste todos los pasos, ¡**felicidades!** 🎉

DNSX está completamente integrado en el pipeline de escaneo.

---

*Documento de Instrucciones*  
*Generado: 2026-03-19*  
*Para usar con rama: feature/dnsx-ptr-resolver*  
*Estado: LISTO PARA DESPLIEGUE*

