using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using EscapeTogether.Client.Models;

namespace EscapeTogether.Client.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsFilePath;
    public EditionProfile Edition { get; }

    public SettingsService()
    {
        Edition = LoadEditionProfile();

        string appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "EscapeTogether");
        Directory.CreateDirectory(appDataDir);

        string safeKey = string.IsNullOrWhiteSpace(Edition.EditionKey) ? "lan" : Edition.EditionKey.Trim().ToLowerInvariant();
        _settingsFilePath = Path.Combine(appDataDir, $"settings.{safeKey}.json");
    }

    public ClientSettings Load()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                ClientSettings? loaded = JsonSerializer.Deserialize<ClientSettings>(json, JsonOptions);
                if (loaded is not null)
                {
                    loaded.ServerHost = string.IsNullOrWhiteSpace(loaded.ServerHost) ? "127.0.0.1" : loaded.ServerHost.Trim();
                    loaded.ServerPort = loaded.ServerPort is >= 1 and <= 65535 ? loaded.ServerPort : 5500;
                    loaded.InternetServerUrl = string.IsNullOrWhiteSpace(loaded.InternetServerUrl)
                        ? Edition.DefaultInternetUrl
                        : loaded.InternetServerUrl.Trim();
                    loaded.MusicVolume = Math.Clamp(loaded.MusicVolume, 0.0, 1.0);
                    loaded.SfxVolume = Math.Clamp(loaded.SfxVolume, 0.0, 1.0);
                    return loaded;
                }
            }
        }
        catch
        {
            // Fallback safely to edition defaults.
        }

        return new ClientSettings
        {
            ConnectionMode = Edition.DefaultMode,
            InternetServerUrl = Edition.DefaultInternetUrl
        };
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

    private static EditionProfile LoadEditionProfile()
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "edition.json");
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                EditionProfile? profile = JsonSerializer.Deserialize<EditionProfile>(json, JsonOptions);
                if (profile is not null)
                {
                    return profile;
                }
            }
        }
        catch
        {
        }

        return new EditionProfile();
    }
}
