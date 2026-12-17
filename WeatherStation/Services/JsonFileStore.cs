using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WeatherStation.Services;

/// <summary>
/// Reads and writes JSON files in the app data directory (FileSystem.AppDataDirectory).
/// It never throws for the usual problems:
///  - missing file (first run)        → returns a new, empty object
///  - damaged / invalid JSON          → keeps a ".corrupt" backup, returns a new object, records a warning
///  - disk / permission errors        → returns a new object (load) or false (save), records a warning
/// Saves go to a temporary file first and are then moved over the real file, so a crash
/// half-way through a save cannot leave a half-written file behind.
/// </summary>
public class JsonFileStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _folder;

    // One lock for all files keeps things simple; file operations here are small and quick.
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly List<string> _warnings = new();

    public JsonFileStore() : this(FileSystem.AppDataDirectory) { }

    public JsonFileStore(string folder)
    {
        _folder = folder;
        Directory.CreateDirectory(_folder);
    }

    public string Folder => _folder;

    /// <summary>Problems found while loading, shown once to the user by the home page.</summary>
    public IReadOnlyList<string> TakeWarnings()
    {
        lock (_warnings)
        {
            var copy = _warnings.ToList();
            _warnings.Clear();
            return copy;
        }
    }

    public async Task<T> LoadAsync<T>(string fileName) where T : new()
    {
        await _lock.WaitAsync();
        try
        {
            string path = PathFor(fileName);
            if (!File.Exists(path))
                return new T(); // first run

            string json = await File.ReadAllTextAsync(path);
            return Deserialize<T>(fileName, path, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddWarning($"Could not read {fileName}: {ex.Message}");
            return new T();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Synchronous load, only used for the tiny settings file at start-up so the theme
    /// and text size are applied before the first page is drawn.
    /// </summary>
    public T Load<T>(string fileName) where T : new()
    {
        _lock.Wait();
        try
        {
            string path = PathFor(fileName);
            if (!File.Exists(path))
                return new T();

            return Deserialize<T>(fileName, path, File.ReadAllText(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AddWarning($"Could not read {fileName}: {ex.Message}");
            return new T();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<bool> SaveAsync<T>(string fileName, T data)
    {
        await _lock.WaitAsync();
        try
        {
            string path = PathFor(fileName);
            string tempPath = path + ".tmp";
            string json = JsonSerializer.Serialize(data, Options);
            await File.WriteAllTextAsync(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Debug.WriteLine($"[JsonFileStore] Save of {fileName} failed: {ex}");
            AddWarning($"Could not save {fileName}: {ex.Message}");
            return false;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task DeleteAsync(string fileName)
    {
        await _lock.WaitAsync();
        try
        {
            string path = PathFor(fileName);
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"[JsonFileStore] Delete of {fileName} failed: {ex}");
        }
        finally
        {
            _lock.Release();
        }
    }

    private T Deserialize<T>(string fileName, string path, string json) where T : new()
    {
        if (string.IsNullOrWhiteSpace(json))
            return new T();

        try
        {
            return JsonSerializer.Deserialize<T>(json, Options) ?? new T();
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"[JsonFileStore] {fileName} is damaged: {ex.Message}");
            BackupCorruptFile(path);
            AddWarning($"Saved data in {fileName} was damaged and has been reset (a backup was kept).");
            return new T();
        }
    }

    private static void BackupCorruptFile(string path)
    {
        try
        {
            File.Copy(path, path + ".corrupt", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A failed backup must not stop the app from starting.
            Debug.WriteLine($"[JsonFileStore] Could not back up {path}: {ex.Message}");
        }
    }

    private string PathFor(string fileName) => Path.Combine(_folder, fileName);

    private void AddWarning(string message)
    {
        lock (_warnings)
            _warnings.Add(message);
    }
}
