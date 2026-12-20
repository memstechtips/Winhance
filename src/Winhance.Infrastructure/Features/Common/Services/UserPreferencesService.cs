using System.Text.Json;
using Winhance.Core.Features.Common.Enums;
using Winhance.Core.Features.Common.Helpers;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.Common.Models;

namespace Winhance.Infrastructure.Features.Common.Services;

internal class UserPreferencesService(
    ILogService logService,
    IInteractiveUserService interactiveUserService,
    IFileSystemService fileSystemService) : IUserPreferencesService
{
    private const string PreferencesFileName = "UserPreferences.json";

    // Serializes file I/O — multiple fire-and-forget SetPreferenceAsync calls
    // from startup paths (NewBadgeService, ScriptMigrationService, StartupOrchestrator)
    // raced through read-modify-write and lost writes.
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    // Winhance is the only writer of the file, so it is parsed once and each save refreshes this copy. Guarded by
    // _fileLock.
    private Dictionary<string, object>? _cache;

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
    };

    private async Task<T> WithLockAsync<T>(Func<Task<T>> action)
    {
        await _fileLock.WaitAsync().ConfigureAwait(false);
        try { return await action().ConfigureAwait(false); }
        finally { _fileLock.Release(); }
    }

    private string GetPreferencesFilePath()
    {
        try
        {
            string localAppData = interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.LocalApplicationData);

            if (string.IsNullOrEmpty(localAppData))
            {
                logService.Log(LogLevel.Error, "LocalApplicationData folder path is empty");
                localAppData = fileSystemService.CombinePath(interactiveUserService.GetInteractiveUserFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
                logService.Log(LogLevel.Info, $"Using fallback path: {localAppData}");
            }

            string appDataPath = fileSystemService.CombinePath(AppDataPaths.UserRoot(localAppData), "Config");

            if (!fileSystemService.DirectoryExists(appDataPath))
            {
                fileSystemService.CreateDirectory(appDataPath);
                logService.Log(LogLevel.Info, $"Created preferences directory: {appDataPath}");
            }

            return fileSystemService.CombinePath(appDataPath, PreferencesFileName);
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Error, $"Error getting preferences file path: {ex.Message}");

            string tempPath = fileSystemService.CombinePath(fileSystemService.GetTempPath(), "Winhance", "Config");
            fileSystemService.CreateDirectory(tempPath);
            string tempFilePath = fileSystemService.CombinePath(tempPath, PreferencesFileName);

            logService.Log(LogLevel.Warning, $"Using fallback temporary path: {tempFilePath}");
            return tempFilePath;
        }
    }

    // Return a copy: callers edit the dictionary and hand it back to SavePreferencesAsync.
    public Task<Dictionary<string, object>> GetPreferencesAsync() =>
        WithLockAsync(async () => new Dictionary<string, object>(await LoadUnsafeAsync().ConfigureAwait(false)));

    private async Task<Dictionary<string, object>> LoadUnsafeAsync()
    {
        if (_cache != null)
            return _cache;

        try
        {
            string filePath = GetPreferencesFilePath();
            string? json = fileSystemService.FileExists(filePath)
                ? await fileSystemService.ReadAllTextAsync(filePath).ConfigureAwait(false)
                : null;
            return _cache = Parse(json, filePath);
        }
        catch (Exception ex)
        {
            LogError("getting user preferences", ex);
            return new Dictionary<string, object>();
        }
    }

    // A corrupt file stays corrupt until the next save replaces it, so it is cached as empty; a read that failed
    // (the file held by another process) is not cached and is tried again.
    private Dictionary<string, object> Parse(string? json, string filePath)
    {
        if (json == null)
        {
            logService.Log(LogLevel.Info, $"User preferences file does not exist at '{filePath}', returning empty preferences");
            return new Dictionary<string, object>();
        }

        if (json.Length == 0)
        {
            logService.Log(LogLevel.Warning, "Preferences file exists but is empty");
            return new Dictionary<string, object>();
        }

        Dictionary<string, object>? preferences;
        try
        {
            preferences = JsonSerializer.Deserialize<Dictionary<string, object>>(json);
        }
        catch (JsonException ex)
        {
            logService.Log(LogLevel.Error, $"Preferences file is not valid JSON, using empty preferences: {ex.Message}");
            return new Dictionary<string, object>();
        }

        if (preferences == null)
        {
            logService.Log(LogLevel.Warning, "Deserialized preferences is null, returning empty dictionary");
            return new Dictionary<string, object>();
        }

        logService.Log(LogLevel.Info, $"Loaded {preferences.Count} preferences from '{filePath}'");
        return preferences;
    }

    // The sync twin for GetPreference, where an await on the UI thread deadlocks.
    private Dictionary<string, object> LoadUnsafe()
    {
        if (_cache != null)
            return _cache;

        try
        {
            string filePath = GetPreferencesFilePath();
            string? json = fileSystemService.FileExists(filePath) ? fileSystemService.ReadAllText(filePath) : null;
            return _cache = Parse(json, filePath);
        }
        catch (Exception ex)
        {
            LogError("getting user preferences", ex);
            return new Dictionary<string, object>();
        }
    }

    private void LogError(string context, Exception ex)
    {
        logService.Log(LogLevel.Error, $"Error {context}: {ex.Message}");
        if (ex.InnerException != null)
            logService.Log(LogLevel.Error, $"Inner exception: {ex.InnerException.Message}");
    }

    public Task<OperationResult> SavePreferencesAsync(Dictionary<string, object> preferences) =>
        WithLockAsync(() => SavePreferencesUnsafeAsync(preferences));

    private async Task<OperationResult> SavePreferencesUnsafeAsync(Dictionary<string, object> preferences)
    {
        // Until the write is confirmed, the file may hold either version.
        _cache = null;
        try
        {
            string filePath = GetPreferencesFilePath();

            string json = JsonSerializer.Serialize(preferences, WriteOptions);

            string? directory = fileSystemService.GetDirectoryName(filePath);
            if (directory != null && !fileSystemService.DirectoryExists(directory))
            {
                fileSystemService.CreateDirectory(directory);
            }

            await fileSystemService.WriteAllTextAsync(filePath, json).ConfigureAwait(false);

            if (fileSystemService.FileExists(filePath))
            {
                // Parsed back from what was written, so a read after a save sees the same JsonElement values a
                // fresh load would, not the caller's live objects.
                _cache = JsonSerializer.Deserialize<Dictionary<string, object>>(json);
                logService.Log(LogLevel.Info, $"User preferences saved successfully to '{filePath}'");
                return OperationResult.Succeeded();
            }

            logService.Log(LogLevel.Error, $"File not found after writing: '{filePath}'");
            return OperationResult.Failed($"File not found after writing: '{filePath}'");
        }
        catch (Exception ex)
        {
            LogError("saving user preferences", ex);
            return OperationResult.Failed(ex.Message, ex);
        }
    }

    // Hold the file lock across the whole read-modify-write so concurrent
    // SetPreferenceAsync calls don't clobber each other's writes.
    public Task<OperationResult> SetPreferenceAsync<T>(string key, T value) =>
        WithLockAsync(async () =>
        {
            try
            {
                var preferences = new Dictionary<string, object>(await LoadUnsafeAsync().ConfigureAwait(false));
                preferences[key] = value!;

                var result = await SavePreferencesUnsafeAsync(preferences).ConfigureAwait(false);
                if (result.Success)
                    logService.Log(LogLevel.Info, $"Successfully saved preference '{key}'");
                else
                    logService.Log(LogLevel.Error, $"Failed to save preference '{key}'");

                return result;
            }
            catch (Exception ex)
            {
                logService.Log(LogLevel.Error, $"Error setting preference '{key}': {ex.Message}");
                return OperationResult.Failed(ex.Message, ex);
            }
        });

    // Same lock as the writers: File.WriteAllTextAsync does not share the file for reading, so an unlocked read
    // during a save throws "being used by another process" and quietly hands back the default.
    public T GetPreference<T>(string key, T defaultValue)
    {
        object? value;
        _fileLock.Wait();
        try
        {
            if (!LoadUnsafe().TryGetValue(key, out value))
                return defaultValue;
        }
        finally
        {
            _fileLock.Release();
        }

        return ConvertValue(key, value, defaultValue);
    }

    private T ConvertValue<T>(string key, object? value, T defaultValue)
    {
        try
        {
            if (value is T typedValue)
                return typedValue;

            if (typeof(T) == typeof(bool) && value != null)
            {
                if (value is JsonElement jeNum && jeNum.ValueKind == JsonValueKind.Number)
                    return (T)(object)(jeNum.GetDouble() != 0);

                var valueStr = value.ToString()?.ToLowerInvariant();
                if (valueStr is "true" or "1")
                    return (T)(object)true;
                if (valueStr is "false" or "0")
                    return (T)(object)false;
            }

            if (value is JsonElement je)
            {
                var deserialized = je.Deserialize<T>();
                if (deserialized != null)
                    return deserialized;
            }

            if (value != null)
                return (T)Convert.ChangeType(value, typeof(T));
        }
        catch (Exception ex)
        {
            logService.Log(LogLevel.Error, $"Error converting preference value for key '{key}': {ex.Message}");
        }

        return defaultValue;
    }
}
