using System.Text.Json;
using System.Text.Json.Serialization;
using QMusic.Application.Abstractions;
using QMusic.Application.Localization;
using QMusic.Application.Models;
using QMusic.Domain.Downloads;

namespace QMusic.Infrastructure.Settings;

public sealed class JsonAppSettingsService : IAppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _settingsFile;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public JsonAppSettingsService()
    {
        var dataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QMusic");
        _settingsFile = Path.Combine(dataDirectory, "settings.json");
    }

    public AppSettings Current { get; private set; } = new();

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(_settingsFile))
            {
                await SaveCoreAsync(Current, cancellationToken);
                return;
            }

            try
            {
                await using var stream = File.OpenRead(_settingsFile);
                var loaded = await JsonSerializer.DeserializeAsync<AppSettings>(
                    stream,
                    JsonOptions,
                    cancellationToken);

                if (loaded is not null)
                {
                    Current = Normalize(loaded);
                }
            }
            catch (JsonException)
            {
                Current = Normalize(new AppSettings());
                await SaveCoreAsync(Current, cancellationToken);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(
        AppSettings settings,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var normalized = Normalize(settings);
            await SaveCoreAsync(normalized, cancellationToken);
            Current = normalized;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateAsync(
        Func<AppSettings, AppSettings> update,
        CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var normalized = Normalize(update(Current));
            await SaveCoreAsync(normalized, cancellationToken);
            Current = normalized;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task SaveCoreAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(_settingsFile)!;
        Directory.CreateDirectory(directory);
        Directory.CreateDirectory(settings.DownloadDirectory);

        var temporaryFile = _settingsFile + ".tmp";
        await using (var stream = File.Create(temporaryFile))
        {
            await JsonSerializer.SerializeAsync(stream, settings, JsonOptions, cancellationToken);
        }

        File.Move(temporaryFile, _settingsFile, true);
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var fallbackDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "QMusic");

        var downloadDirectory = string.IsNullOrWhiteSpace(settings.DownloadDirectory)
            ? fallbackDirectory
            : settings.DownloadDirectory.Trim();

        try
        {
            downloadDirectory = Path.GetFullPath(downloadDirectory);
        }
        catch (Exception)
        {
            downloadDirectory = fallbackDirectory;
        }

        if (!Enum.IsDefined(settings.DownloadQuality))
        {
            settings = settings with { DownloadQuality = AudioQuality.VeryHigh };
        }

        if (!Enum.IsDefined(settings.Theme))
        {
            settings = settings with { Theme = AppTheme.Dark };
        }

        return settings with
        {
            DownloadDirectory = downloadDirectory,
            Volume = Math.Clamp(settings.Volume, 0d, 1d),
            Language = LocalizationService.NormalizeLanguage(settings.Language)
        };
    }
}