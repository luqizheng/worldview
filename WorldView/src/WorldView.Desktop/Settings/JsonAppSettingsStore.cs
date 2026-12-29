using System;
using System.IO;
using System.Text.Json;

namespace WorldView.Desktop.Settings;

/// <summary>Application-level preferences (independent from project data).</summary>
public sealed record AppSettings(
    bool LowZoomPerformanceModeEnabled = false,
    int LowZoomMaxDrawItems = AppSettingsService.DefaultVisibleSetBudget);

/// <summary>
/// JSON store for application preferences. Default location:
/// %LOCALAPPDATA%/WorldView/preferences/app-settings.json (same root as recent projects).
/// Unavailable/corrupt storage degrades to defaults without affecting the main workflow.
/// </summary>
public sealed class JsonAppSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _filePath;
    private readonly object _gate = new();

    public JsonAppSettingsStore(string? baseDirectory = null)
    {
        var root = baseDirectory ?? GetDefaultBaseDirectory();
        _filePath = Path.Combine(root, "preferences", "app-settings.json");
    }

    public AppSettings Load()
    {
        try
        {
            lock (_gate)
            {
                if (!File.Exists(_filePath))
                    return new AppSettings();

                var dto = JsonSerializer.Deserialize<AppSettingsDto>(File.ReadAllText(_filePath), SerializerOptions)
                    ?? new AppSettingsDto();
                var budget = AppSettingsService.IsSupportedBudget(dto.LowZoomMaxDrawItems)
                    ? dto.LowZoomMaxDrawItems
                    : AppSettingsService.DefaultVisibleSetBudget;
                return new AppSettings(dto.LowZoomPerformanceModeEnabled, budget);
            }
        }
        catch (Exception)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            lock (_gate)
            {
                var directory = Path.GetDirectoryName(_filePath)!;
                Directory.CreateDirectory(directory);
                var dto = new AppSettingsDto
                {
                    LowZoomPerformanceModeEnabled = settings.LowZoomPerformanceModeEnabled,
                    LowZoomMaxDrawItems = settings.LowZoomMaxDrawItems,
                };
                File.WriteAllText(_filePath, JsonSerializer.Serialize(dto, SerializerOptions));
            }
        }
        catch (Exception)
        {
            // Best-effort preference persistence; never block opening maps.
        }
    }

    private static string GetDefaultBaseDirectory()
    {
        if (OperatingSystem.IsWindows())
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WorldView");
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Library", "Application Support", "WorldView");
        }

        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".worldview");
    }

    private sealed class AppSettingsDto
    {
        public bool LowZoomPerformanceModeEnabled { get; set; }
        public int LowZoomMaxDrawItems { get; set; } = AppSettingsService.DefaultVisibleSetBudget;
    }
}
