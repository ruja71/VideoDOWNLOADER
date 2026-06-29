using System.Text.Json;
using VideoDownloader.Core.Entities;

namespace VideoDownloader.Application.Services;

/// <summary>Persists the download queue to a JSON file and loads it on startup.</summary>
public class QueuePersistenceService
{
    private readonly string _filePath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        IncludeFields = false
    };

    /// <param name="filePath">Path to the JSON file. Defaults to %LOCALAPPDATA%/VideoDownloader/queue.json.</param>
    public QueuePersistenceService(string? filePath = null)
    {
        var baseDir = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "VideoDownloader");

        Directory.CreateDirectory(baseDir);
        _filePath = Path.Combine(baseDir, "queue.json");
    }

    /// <summary>Loads the saved queue from disk, or returns an empty list.</summary>
    public List<DownloadTask> Load()
    {
        if (!File.Exists(_filePath))
            return [];

        try
        {
            var json = File.ReadAllText(_filePath);
            return JsonSerializer.Deserialize<List<DownloadTask>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    /// <summary>Saves the queue to disk.</summary>
    public void Save(IReadOnlyList<DownloadTask> tasks)
    {
        try
        {
            var json = JsonSerializer.Serialize(tasks, JsonOptions);
            File.WriteAllText(_filePath, json);
        }
        catch
        {
            // Silently fail on save errors
        }
    }
}
