using System.Text.Json;
using System.Text.Json.Serialization;
using FrameTrace.Domain;

namespace FrameTrace.Persistence;

/// <summary>Loads and saves <see cref="AppSettings"/> as JSON with atomic writes. Secrets are never stored here.</summary>
public sealed class JsonSettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public string DataDirectory { get; }
    public string FilePath { get; }

    public JsonSettingsStore(string? dataDirectory = null)
    {
        DataDirectory = string.IsNullOrWhiteSpace(dataDirectory) ? DefaultDataDirectory : dataDirectory!;
        Directory.CreateDirectory(DataDirectory);
        FilePath = Path.Combine(DataDirectory, "settings.json");
    }

    public static string DefaultDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrameTrace");

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            string json = File.ReadAllText(FilePath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, Options);
            return Sanitize(settings ?? new AppSettings());
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var clean = Sanitize(settings);
        Directory.CreateDirectory(DataDirectory);
        string json = JsonSerializer.Serialize(clean, Options);
        string tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, FilePath, true);
    }

    public void Reset()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { /* ignore */ }
    }

    private static AppSettings Sanitize(AppSettings s)
    {
        return s with
        {
            HardwareSampleIntervalMs = Math.Clamp(s.HardwareSampleIntervalMs, 250, 10000),
            DefaultCaptureDurationSeconds = Math.Clamp(s.DefaultCaptureDurationSeconds, 5, 1800),
            MinCaptureDurationSeconds = 5,
            MaxCaptureDurationSeconds = 1800,
            StutterThresholdRatio = Math.Clamp(s.StutterThresholdRatio, 1.2, 10.0),
            MinSpikeMs = Math.Clamp(s.MinSpikeMs, 1.0, 100.0),
            StutterRobustZ = Math.Clamp(s.StutterRobustZ, 1.0, 20.0),
            SlowFrameRatio = Math.Clamp(s.SlowFrameRatio, 1.2, 10.0),
            SlowFrameThresholdMs = Math.Clamp(s.SlowFrameThresholdMs, 0.0, 500.0),
            LongFreezeMs = Math.Clamp(s.LongFreezeMs, 50.0, 5000.0),
            RepeatedSpikeCount = Math.Clamp(s.RepeatedSpikeCount, 2, 50),
            NetworkPingCount = Math.Clamp(s.NetworkPingCount, 1, 100),
            NetworkPingIntervalMs = Math.Clamp(s.NetworkPingIntervalMs, 100, 2000),
            NetworkEndpoint = string.IsNullOrWhiteSpace(s.NetworkEndpoint) ? "1.1.1.1" : s.NetworkEndpoint.Trim(),
            AiBaseUrl = string.IsNullOrWhiteSpace(s.AiBaseUrl) ? "https://api.openai.com/v1" : s.AiBaseUrl.Trim(),
            AiModel = string.IsNullOrWhiteSpace(s.AiModel) ? "gpt-4o-mini" : s.AiModel.Trim(),
            PresentMonPath = (s.PresentMonPath ?? "").Trim(),
        };
    }
}
