using System.IO;
using System.Text.Json;
using EscapeTogether.Client.Models;

namespace EscapeTogether.Client.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _settingsFilePath;

    public SettingsService()
    {
        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EscapeTogether");
        Directory.CreateDirectory(appDataDir);
        _settingsFilePath = Path.Combine(appDataDir, "settings.json");
    }

    public ClientSettings Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                ClientSettings? loaded = JsonSerializer.Deserialize<ClientSettings>(json);
                if (loaded is not null)
                {
                    loaded.ServerHost = string.IsNullOrWhiteSpace(loaded.ServerHost) ? "127.0.0.1" : loaded.ServerHost.Trim();
                    loaded.ServerPort = loaded.ServerPort is >= 1 and <= 65535 ? loaded.ServerPort : 5500;
                    loaded.MusicVolume = Math.Clamp(loaded.MusicVolume, 0.0, 1.0);
                    loaded.SfxVolume = Math.Clamp(loaded.SfxVolume, 0.0, 1.0);
                    return loaded;
                }
            }
        }
        catch
        {
            // Fallback safely to defaults if settings file is corrupted or inaccessible.
        }

        return new ClientSettings();
    }

    public void Save(ClientSettings settings)
    {
        try
        {
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(_settingsFilePath, json);
        }
        catch
        {
            // Never crash the app if settings cannot be persisted.
        }
    }
}
