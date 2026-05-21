# 🔬 ANÁLISIS TÉCNICO: Cómo EnsureCreated() Elimina la BD

## El Problema Exacto

### Código Problemático
```csharp
// BackEnd/Program.cs:122
dbContext.Database.EnsureCreated();
```

### Lo que Intenta Hacer
```sql
-- EF Core intenta ejecutar:
CREATE DATABASE jorge;
```

### Por Qué Falla
```
Usuario: practicas
Permisos: CONNECT (en postgres default), pero NO CREATEDB
          ↓
PostgreSQL rechaza:
"ERROR 42501: permission denied to create database"
```

---

## La Trampa: EF Core Intenta Limpiar

Cuando `EnsureCreated()` falla durante `CREATE DATABASE`, EF Core puede:

1. **Intentar rollback parcial**
   ```
   ← Algunos cambios pueden haberse ejecutado parcialmente
   ```

2. **Intentar DROP TABLE para limpiar**
   ```sql
   -- EF Core puede ejecutar:
   DROP TABLE IF EXISTS usuarios;
   DROP TABLE IF EXISTS scans;
   -- etc.
   ```

3. **Dejar la BD en estado inconsistente**
   ```
   - BD no existe completamente creada
   - Tablas fueron eliminadas durante el intento de rollback
   - BD marked como "corrupted" por PostgreSQL
   ```

4. **Excepción capturada y IGNORADA**
   ```csharp
   catch (Npgsql.PostgresException ex)
   {
       // ← El código ignora el error y continúa
       Console.WriteLine($"⚠️ Advertencia al crear BD: {ex.Message}");
       // La app continúa como si nada pasó
   }
   ```

---

## Secuencia de Eventos Documentada

### Momento 1: Intento de Creación
```log
fail: Microsoft.EntityFrameworkCore.Database.Connection[20004]
      An error occurred using the connection to database 'jorge'

fail: Microsoft.EntityFrameworkCore.Database.Command[20102]
      Failed executing DbCommand (134ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      CREATE DATABASE jorge;

fail: Npgsql.PostgresException: 42501: permission denied to create database
```

**¿Qué pasó?**
- EF Core ejecutó: CREATE DATABASE jorge
- PostgreSQL rechazó (sin permisos CREATEDB)
- Excepción lanzada

### Momento 2: Intento de Cleanup (Implícito)
```
EF Core intenta limpiar el estado inconsistente:
  ├─ Puede executar: DROP TABLE ...
  ├─ Puede executar: DROP SCHEMA ...
  └─ Puede dejar BD en estado limbo
```

### Momento 3: Excepción Ignorada
```csharp
catch (Npgsql.PostgresException ex)
{
    Console.WriteLine($"⚠️ Advertencia...");
    // ← SE IGNORA EL ERROR
}
// ← La app continúa como si nada hubiera pasado
```

### Momento 4: Usuario Intenta Usar BD
```log
ScanQueueProcessor: Intentando SELECT * FROM usuarios

Npgsql.PostgresException: 3D000: database "jorge" does not exist
```

**¿Qué pasó?**
- La BD no existe (o está corrupta)
- El código intenta selectear datos
- Falla: database does not exist

---

## Comparación: EnsureCreated() vs Migrate()

### ❌ EnsureCreated()

```csharp
dbContext.Database.EnsureCreated();
```

**Flujo:**
```
1. Intenta: CREATE DATABASE
2. Si falla: Intenta limpiar (DROP TABLE)
3. Si sucede error: Deja BD corrupta
4. Error ignorado: App continúa
5. Resultado: BD inutilizable
```

**Peligro:**
- Requiere permisos CREATEDB
- Intenta crear BD completa
- Puede eliminar tablas durante cleanup
- Silencia excepciones críticas

---

### ✅ Migrate()

```csharp
dbContext.Database.Migrate();
```

**Flujo:**
```
1. Verifica: ¿BD existe?
2. Si NO existe: Falla limpiamente
3. Si existe: Aplica migraciones
4. Error explícito: Falla visible
5. Resultado: BD íntegra o error claro
```

**Ventajas:**
- NO intenta CREATE DATABASE
- NO requiere permisos CREATEDB
- Fallos son explícitos y visibles
- NO silencia excepciones críticas

---

## Por Qué PostgreSQL Puede Dejar BD Corrupta

### El Mecanismo

```sql
-- EF Core intenta:
CREATE DATABASE jorge;
↓
PostgreSQL comienza la transacción de creación
↓
Usuario 'practicas' no tiene CREATEDB
↓
PostgreSQL RECHAZA la operación
↓
Pero puede haber dejado:
  • BD parcialmente creada
  • Sistema de archivos en estado inconsistente
  • Metadata de BD sin limpiar
↓
Resultado: BD "existe" pero está rota
```

### Síntomas de BD Corrupta

```
SÍNTOMA 1:
psql -U postgres -d jorge
→ ERROR: database "jorge" does not exist

SÍNTOMA 2:
SELECT datname FROM pg_database WHERE datname='jorge';
→ (No hay resultado, o status inconsistente)

SÍNTOMA 3:
pg_dump jorge
→ ERROR: database does not exist
```

---

## El Error Técnico en EF Core

### Código problemático en Program.cs

```csharp
dbContext.Database.EnsureCreated();  // ← Línea 122
```

### Internamente, EF Core hace:

```csharp
public class RelationalDatabaseCreator
{
    public bool EnsureCreated()
    {
        // Intenta crear la BD
        if (!Exists())
        {
            Create();  // ← Ejecuta: CREATE DATABASE
            CreateTables();
        }
        return true;
    }

    public void Create()
    {
        var sql = $"CREATE DATABASE {_databaseName};";
        ExecuteNonQuery(sql);  // ← FALLA aquí sin permisos
    }
}
```

Cuando `Create()` falla:
- La excepción sube al `catch` en Program.cs
- El error es IGNORADO
- La BD queda en estado indeterminado

---

## Solución: Migrate()

### Código seguro

```csharp
dbContext.Database.Migrate();  // ← SEGURO
```

### Internamente, EF Core hace:

```csharp
public class RelationalMigrator
{
    public async Task MigrateAsync()
    {
        // Verifica si BD existe
        if (!await Exists())
        {
            throw new InvalidOperationException(
                "Database 'jorge' does not exist");  // ← Error EXPLÍCITO
        }
        
        // Solo aplica migraciones
        var migrations = GetPendingMigrations();
        foreach (var migration in migrations)
        {
            ApplyMigration(migration);
        }
    }
}
```

Ventajas:
- ✅ Verifica existencia ANTES de actuar
- ✅ NO intenta crear BD
- ✅ Falla explícitamente si BD no existe
- ✅ NO silencia excepciones

---

## Por Qué Funciona Con `Migrate()`

### Flujo Seguro

```
1. Migrate() verifica: ¿BD 'jorge' existe?
   ↓
2. Si NO → Lanza: InvalidOperationException (explícito)
   ↓
3. Si SÍ → Aplica migraciones progresivamente
   ↓
4. Cada migración:
   └─ Crea tabla si no existe
   └─ Crea índices
   └─ No borra nada existente
   ↓
5. Resultado: BD con estado consistente
```

### No Requiere Permisos Especiales

```sql
-- Migrate() ejecuta:
CREATE TABLE IF NOT EXISTS usuarios ...;
CREATE TABLE IF NOT EXISTS scans ...;
CREATE INDEX IF NOT EXISTS idx_... ON ...;

-- NO ejecuta:
CREATE DATABASE jorge;  ← ❌ Esto requiere CREATEDB
```

---

## Verificación: Qué Ejecutó EF Core

### En appsettings.json:
```json
{
  "Logging": {
    "LogLevel": {
      "Microsoft.EntityFrameworkCore": "Debug"
    }
  }
}
```

### En logs, buscar:
```
info: Microsoft.EntityFrameworkCore.Database.Command[20101]
      Executed DbCommand (101ms) [Parameters=[], CommandType='Text', CommandTimeout='30']
      CREATE DATABASE jorge;
      ← ✅ Esto prueba que EnsureCreated() intentó ejecutar
```

---

## Conclusión

**El problema exacto es:**

```
Program.cs:122 ejecuta: dbContext.Database.EnsureCreated()
                                ↓
Esto intenta: CREATE DATABASE jorge
                                ↓
Falla por: usuario 'practicas' sin CREATEDB
                                ↓
EF Core intenta limpiar durante el error
                                ↓
BD queda: corrupta/eliminada
                                ↓
Error es: IGNORADO por el catch
                                ↓
Resultado: BD inutilizable, usuario no lo sabe
```

**La solución:**

```
Cambiar a: dbContext.Database.Migrate()
                                ↓
Esto SOLO: aplica migraciones a BD existente
                                ↓
NO intenta: CREATE DATABASE
                                ↓
Falla explícitamente: si BD no existe
                                ↓
Nunca corrompe: BD existente
```

---

## Referencias Técnicas

- **EF Core Docs:** https://learn.microsoft.com/en-us/ef/core/managing-schemas/
- **PostgreSQL Docs:** https://www.postgresql.org/docs/current/sql-createdatabase.html
- **Npgsql Error Codes:** https://www.postgresql.org/docs/current/errcodes-appendix.html
  - 42501: insufficient_privilege (no CREATEDB)
  - 3D000: db_does_not_exist

