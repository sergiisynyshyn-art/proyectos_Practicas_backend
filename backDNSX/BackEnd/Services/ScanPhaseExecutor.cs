using System.Text.Json;

namespace BackEnd.Services;

/// <summary>
/// Abstracción reutilizable para ejecutar fases de un escaneo
/// Encapsula: reintentos, logging, manejo de errores, timeouts
/// </summary>
public class ScanPhaseExecutor
{
    private readonly ILogger _logger;
    private readonly int _maxRetries;
    private readonly int _delayBetweenRetriesMs;
    private readonly TimeSpan _timeout;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public class PhaseResult<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? Error { get; set; }
        public string? ErrorMessage { get; set; }
        public TimeSpan Duration { get; set; }
    }

    public ScanPhaseExecutor(ILogger logger, int maxRetries = 3, int delayBetweenRetriesMs = 1000, int timeoutSeconds = 300)
    {
        _logger = logger;
        _maxRetries = maxRetries;
        _delayBetweenRetriesMs = delayBetweenRetriesMs;
        _timeout = TimeSpan.FromSeconds(timeoutSeconds);
    }

    /// <summary>
    /// Ejecuta una fase con reintentos automáticos y manejo de errores
    /// </summary>
    public async Task<PhaseResult<T>> ExecutePhaseAsync<T>(
        string phaseName,
        Func<CancellationToken, Task<T>> executeFunc,
        CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        var result = new PhaseResult<T> { Success = false };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);

        _logger.LogInformation("[Fase: {PhaseName}] Iniciando... (timeout: {Timeout}s, reintentos: {MaxRetries})",
            phaseName, _timeout.TotalSeconds, _maxRetries);

        for (int attempt = 1; attempt <= _maxRetries; attempt++)
        {
            try
            {
                _logger.LogInformation("[Fase: {PhaseName}] Intento {Attempt}/{MaxRetries}", phaseName, attempt, _maxRetries);

                var data = await executeFunc(cts.Token);
                result.Success = true;
                result.Data = data;
                result.Duration = DateTime.UtcNow - startTime;

                _logger.LogInformation("[Fase: {PhaseName}] ✅ Completada exitosamente en {Duration}ms",
                    phaseName, result.Duration.TotalMilliseconds);

                return result;
            }
            catch (OperationCanceledException)
            {
                result.Error = "timeout";
                result.ErrorMessage = $"Timeout después de {_timeout.TotalSeconds}s";
                _logger.LogError("[Fase: {PhaseName}] ⏱️ TIMEOUT: {Message}", phaseName, result.ErrorMessage);
                throw; // Propagar el timeout sin reintentar
            }
            catch (HttpRequestException ex)
            {
                result.Error = "http_error";
                result.ErrorMessage = ex.Message;

                if (attempt < _maxRetries)
                {
                    _logger.LogWarning("[Fase: {PhaseName}] ⚠️ Error HTTP (intento {Attempt}/{MaxRetries}): {Message}. Reintentando en {Delay}ms...",
                        phaseName, attempt, _maxRetries, ex.Message, _delayBetweenRetriesMs);
                    await Task.Delay(_delayBetweenRetriesMs, cancellationToken);
                }
                else
                {
                    _logger.LogError("[Fase: {PhaseName}] ❌ Error HTTP después de {MaxRetries} intentos: {Message}",
                        phaseName, _maxRetries, ex.Message);
                }
            }
            catch (JsonException ex)
            {
                result.Error = "json_parse_error";
                result.ErrorMessage = $"No se pudo parsear JSON: {ex.Message}";
                _logger.LogError("[Fase: {PhaseName}] ❌ Error al parsear JSON: {Message}",
                    phaseName, ex.Message);
                throw; // Los errores de JSON no se reintentarán
            }
            catch (Exception ex)
            {
                result.Error = "unknown_error";
                result.ErrorMessage = ex.Message;

                if (attempt < _maxRetries)
                {
                    _logger.LogWarning("[Fase: {PhaseName}] ⚠️ Error inesperado (intento {Attempt}/{MaxRetries}): {Message}. Reintentando...",
                        phaseName, attempt, _maxRetries, ex.Message);
                    await Task.Delay(_delayBetweenRetriesMs, cancellationToken);
                }
                else
                {
                    _logger.LogError("[Fase: {PhaseName}] ❌ Error inesperado después de {MaxRetries} intentos: {Message}",
                        phaseName, _maxRetries, ex.Message);
                }
            }
        }

        result.Duration = DateTime.UtcNow - startTime;
        return result;
    }

    /// <summary>
    /// Ejecuta una fase sin reintentos (para fases que no deben reintentar)
    /// </summary>
    public async Task<PhaseResult<T>> ExecutePhaseNoRetryAsync<T>(
        string phaseName,
        Func<CancellationToken, Task<T>> executeFunc,
        CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        var result = new PhaseResult<T> { Success = false };

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);

        _logger.LogInformation("[Fase: {PhaseName}] Iniciando (sin reintentos, timeout: {Timeout}s)...",
            phaseName, _timeout.TotalSeconds);

        try
        {
            var data = await executeFunc(cts.Token);
            result.Success = true;
            result.Data = data;
            result.Duration = DateTime.UtcNow - startTime;

            _logger.LogInformation("[Fase: {PhaseName}] ✅ Completada en {Duration}ms",
                phaseName, result.Duration.TotalMilliseconds);

            return result;
        }
        catch (OperationCanceledException)
        {
            result.Error = "timeout";
            result.ErrorMessage = $"Timeout después de {_timeout.TotalSeconds}s";
            _logger.LogError("[Fase: {PhaseName}] ⏱️ TIMEOUT", phaseName);
            throw;
        }
        catch (Exception ex)
        {
            result.Error = ex.GetType().Name;
            result.ErrorMessage = ex.Message;
            result.Duration = DateTime.UtcNow - startTime;

            _logger.LogError(ex, "[Fase: {PhaseName}] ❌ Error: {Message} (duración: {Duration}ms)",
                phaseName, ex.Message, result.Duration.TotalMilliseconds);

            return result;
        }
    }

    /// <summary>
    /// Valida que el resultado tenga datos y no sea null
    /// </summary>
    public bool ValidateResult<T>(PhaseResult<T> result, string phaseName) where T : class
    {
        if (!result.Success)
        {
            _logger.LogWarning("[Validación: {PhaseName}] Fase no exitosa: {Error}", phaseName, result.Error);
            return false;
        }

        if (result.Data == null)
        {
            _logger.LogWarning("[Validación: {PhaseName}] Resultado vacío/null", phaseName);
            return false;
        }

        return true;
    }
}

