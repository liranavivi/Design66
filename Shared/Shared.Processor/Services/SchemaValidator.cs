using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Correlation;
using Shared.Extensions;
using Shared.Processor.Models;
using Json.Schema;

namespace Shared.Processor.Services;

/// <summary>
/// JSON schema validator implementation using JsonSchema.Net with full JSON Schema compliance
/// </summary>
public class SchemaValidator : ISchemaValidator
{
    private readonly ILogger<SchemaValidator> _logger;
    private readonly SchemaValidationConfiguration _config;
    private readonly ActivitySource _activitySource;
    private readonly Dictionary<string, JsonSchema> _schemaCache;
    private readonly object _schemaCacheLock = new();
    private readonly IProcessorHealthMetricsService? _healthMetricsService;

    public SchemaValidator(
        ILogger<SchemaValidator> logger,
        IOptions<SchemaValidationConfiguration> config,
        IProcessorHealthMetricsService? healthMetricsService = null)
    {
        _logger = logger;
        _config = config.Value;
        _activitySource = new ActivitySource(ActivitySources.Validation);
        _schemaCache = new Dictionary<string, JsonSchema>();
        _healthMetricsService = healthMetricsService;
    }

    public async Task<bool> ValidateAsync(string jsonData, string jsonSchema)
    {
        var result = await ValidateWithDetailsAsync(jsonData, jsonSchema);
        return result.IsValid;
    }

    public async Task<SchemaValidationResult> ValidateWithDetailsAsync(string jsonData, string jsonSchema)
    {
        using var activity = _activitySource.StartActivity("ValidateSchema");
        var stopwatch = Stopwatch.StartNew();

        var result = new SchemaValidationResult();

        try
        {
            // Parse and cache schema
            var schema = await GetOrCreateSchemaAsync(jsonSchema);

            // Parse JSON data
            JsonDocument jsonDocument;
            try
            {
                jsonDocument = JsonDocument.Parse(jsonData);
            }
            catch (JsonException ex)
            {
                // Record JSON parsing exception
                _healthMetricsService?.RecordException(ex.GetType().Name, "error", isCritical: false);

                result.IsValid = false;
                result.Errors.Add($"Invalid JSON format: {ex.Message}");
                result.ErrorPath = ex.Path;

                activity?.SetValidationTags(true, false, 1, "unknown", ex.Path);

                if (_config.LogValidationErrors)
                {
                    _logger.LogErrorWithCorrelation(ex, "JSON parsing failed during validation");
                }

                return result;
            }

            // Perform full JSON Schema validation using JsonSchema.Net
            var validationErrors = new List<string>();
            var isValid = ValidateWithJsonSchemaNet(jsonDocument, schema, validationErrors, result);

            result.IsValid = isValid;
            result.Errors = validationErrors;
            
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;

            // Set telemetry tags
            activity?.SetValidationTags(
                true, 
                isValid, 
                validationErrors.Count, 
                "json_schema",
                result.ErrorPath);

            // Log results based on configuration
            if (isValid)
            {
                _logger.LogDebugWithCorrelation("Schema validation passed. Duration: {Duration}ms", stopwatch.ElapsedMilliseconds);
            }
            else
            {
                if (_config.LogValidationErrors)
                {
                    _logger.LogErrorWithCorrelation(
                        "Schema validation failed. Errors: {ErrorCount}, Duration: {Duration}ms, Errors: {Errors}",
                        validationErrors.Count, stopwatch.ElapsedMilliseconds, string.Join("; ", validationErrors));
                }
                else if (_config.LogValidationWarnings)
                {
                    _logger.LogWarningWithCorrelation(
                        "Schema validation failed. Errors: {ErrorCount}, Duration: {Duration}ms",
                        validationErrors.Count, stopwatch.ElapsedMilliseconds);
                }
            }

            return result;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            result.Duration = stopwatch.Elapsed;
            result.IsValid = false;
            result.Errors.Add($"Validation error: {ex.Message}");

            // Record schema validation exception
            _healthMetricsService?.RecordException(ex.GetType().Name, "error", isCritical: false);

            activity?.SetErrorTags(ex)
                    ?.SetValidationTags(true, false, 1, "json_schema");

            _logger.LogErrorWithCorrelation(ex, "Schema validation failed with exception. Duration: {Duration}ms", stopwatch.ElapsedMilliseconds);

            return result;
        }
    }

    private async Task<JsonSchema> GetOrCreateSchemaAsync(string jsonSchema)
    {
        // Create a cache key based on schema content hash
        var schemaHash = jsonSchema.GetHashCode().ToString();

        lock (_schemaCacheLock)
        {
            if (_schemaCache.TryGetValue(schemaHash, out var cachedSchema))
            {
                return cachedSchema;
            }
        }

        // Parse schema (this is CPU-bound, so we'll run it on a background thread)
        var schema = await Task.Run(() =>
        {
            try
            {
                return JsonSchema.FromText(jsonSchema);
            }
            catch (Exception ex)
            {
                // Record schema parsing exception
                _healthMetricsService?.RecordException(ex.GetType().Name, "error", isCritical: true);

                _logger.LogErrorWithCorrelation(ex, "Failed to parse JSON schema");
                throw new InvalidOperationException($"Invalid JSON schema: {ex.Message}", ex);
            }
        });

        // Cache the parsed schema
        lock (_schemaCacheLock)
        {
            if (!_schemaCache.ContainsKey(schemaHash))
            {
                _schemaCache[schemaHash] = schema;

                // Limit cache size to prevent memory issues
                if (_schemaCache.Count > 100)
                {
                    var oldestKey = _schemaCache.Keys.First();
                    _schemaCache.Remove(oldestKey);
                    _logger.LogDebugWithCorrelation("Removed oldest schema from cache. Key: {Key}", oldestKey);
                }
            }
        }

        return schema;
    }

    /// <summary>
    /// Performs full JSON Schema validation using JsonSchema.Net
    /// </summary>
    private bool ValidateWithJsonSchemaNet(JsonDocument data, JsonSchema schema, List<string> errors, SchemaValidationResult result)
    {
        try
        {
            // Validate using JsonSchema.Net
            var evaluationResults = schema.Evaluate(data.RootElement);

            if (evaluationResults.IsValid)
            {
                _logger.LogDebugWithCorrelation("JSON Schema validation passed");
                return true;
            }

            // Extract detailed error information
            ExtractValidationErrors(evaluationResults, errors, result);

            return false;
        }
        catch (Exception ex)
        {
            // Record JSON schema validation exception
            _healthMetricsService?.RecordException(ex.GetType().Name, "error", isCritical: false);

            errors.Add($"Schema validation error: {ex.Message}");
            _logger.LogErrorWithCorrelation(ex, "Error during JSON Schema validation");
            return false;
        }
    }

    /// <summary>
    /// Extracts detailed validation errors from JsonSchema.Net evaluation results
    /// </summary>
    private void ExtractValidationErrors(EvaluationResults evaluationResults, List<string> errors, SchemaValidationResult result)
    {
        try
        {
            // Extract the first error path for the ErrorPath property
            var firstError = GetFirstErrorPath(evaluationResults);
            if (!string.IsNullOrEmpty(firstError))
            {
                result.ErrorPath = firstError;
            }

            // Recursively extract all validation errors
            ExtractErrorsRecursive(evaluationResults, errors, "");
        }
        catch (Exception ex)
        {
            _logger.LogWarningWithCorrelation(ex, "Failed to extract detailed validation errors");
            errors.Add("Schema validation failed with detailed errors unavailable");
        }
    }

    /// <summary>
    /// Recursively extracts validation errors from evaluation results
    /// </summary>
    private void ExtractErrorsRecursive(EvaluationResults results, List<string> errors, string currentPath)
    {
        // Add errors for current result if it's invalid and has error messages
        if (!results.IsValid && results.HasErrors && results.Errors != null)
        {
            var errorPath = string.IsNullOrEmpty(currentPath) ? results.InstanceLocation.ToString() : currentPath;

            foreach (var error in results.Errors)
            {
                var errorMessage = string.IsNullOrEmpty(errorPath)
                    ? $"{error.Key}: {error.Value}"
                    : $"At '{errorPath}' - {error.Key}: {error.Value}";

                errors.Add(errorMessage);
            }
        }

        // Process nested results
        if (results.HasDetails)
        {
            foreach (var detail in results.Details)
            {
                var detailPath = detail.InstanceLocation.ToString();
                ExtractErrorsRecursive(detail, errors, detailPath);
            }
        }
    }

    /// <summary>
    /// Gets the path of the first validation error
    /// </summary>
    private string? GetFirstErrorPath(EvaluationResults results)
    {
        if (!results.IsValid && results.HasErrors)
        {
            var path = results.InstanceLocation.ToString();
            if (!string.IsNullOrEmpty(path))
            {
                return path;
            }
        }

        if (results.HasDetails)
        {
            foreach (var detail in results.Details)
            {
                var path = GetFirstErrorPath(detail);
                if (!string.IsNullOrEmpty(path))
                {
                    return path;
                }
            }
        }

        return null;
    }

    public void Dispose()
    {
        // Clear cached schemas (JsonSchema objects don't need explicit disposal)
        lock (_schemaCacheLock)
        {
            _schemaCache.Clear();
        }

        _activitySource?.Dispose();
    }
}
