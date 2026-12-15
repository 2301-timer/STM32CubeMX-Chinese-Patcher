using System.Text;
using System.Text.Json;
using STM32CubeMX.ChinesePatcher.Core.Abstractions;
using STM32CubeMX.ChinesePatcher.Core.Models;

namespace STM32CubeMX.ChinesePatcher.Core.Services;

public sealed class JsonPatcherSettingsStore : IPatcherSettingsStore
{
    private const int CurrentFormatVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly string _settingsPath;
    private readonly Action<string>? _warning;

    public JsonPatcherSettingsStore(string? settingsPath = null, Action<string>? warning = null)
    {
        _warning = warning;
        _settingsPath = string.IsNullOrWhiteSpace(settingsPath)
            ? DefaultSettingsPath
            : settingsPath;
    }

    public static string DefaultSettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "STM32CubeMX-Chinese-Patcher",
        "settings.json");

    public string SettingsPath => _settingsPath;

    public PatcherSettings Load()
    {
        if (!File.Exists(_settingsPath))
        {
            return PatcherSettings.Empty;
        }

        try
        {
            var json = File.ReadAllText(_settingsPath, Encoding.UTF8);
            var settings = JsonSerializer.Deserialize<PatcherSettings>(json, JsonOptions);
            if (settings is null || settings.FormatVersion != CurrentFormatVersion)
            {
                _warning?.Invoke("汉化恢复记录的格式无法识别，已跳过升级提示。");
                return PatcherSettings.Empty;
            }

            return Normalize(settings);
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or JsonException
            or NotSupportedException
            or ArgumentException)
        {
            _warning?.Invoke($"读取汉化恢复记录失败，已跳过升级提示（{exception.GetType().Name}）。");
            return PatcherSettings.Empty;
        }
    }

    public void Save(PatcherSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var normalized = Normalize(settings with { FormatVersion = CurrentFormatVersion });
        var directory = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = $"{_settingsPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            var content = JsonSerializer.SerializeToUtf8Bytes(normalized, JsonOptions);
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                4096,
                FileOptions.WriteThrough))
            {
                stream.Write(content);
                stream.Flush(true);
            }

            File.Move(temporaryPath, _settingsPath, overwrite: true);
        }
        finally
        {
            TryDelete(temporaryPath);
        }
    }

    private static PatcherSettings Normalize(PatcherSettings settings)
    {
        var lastApplied = settings.LastApplied;
        if (lastApplied is null
            || !PatchUpgradeRecovery.TryNormalizeInstallationPath(lastApplied.RootPath, out var normalizedRoot))
        {
            return PatcherSettings.Empty;
        }

        var normalizedVersion = FileVersionSource.NormalizeVersion(lastApplied.Version) ?? "未知";
        return new PatcherSettings(
            CurrentFormatVersion,
            new LastAppliedPatchRecord(normalizedRoot, normalizedVersion, lastApplied.AppliedAt));
    }

    private void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _warning?.Invoke($"清理汉化恢复临时文件失败（{exception.GetType().Name}）。");
        }
    }
}

public sealed class NullPatcherSettingsStore : IPatcherSettingsStore
{
    public static NullPatcherSettingsStore Instance { get; } = new();

    private NullPatcherSettingsStore()
    {
    }

    public PatcherSettings Load() => PatcherSettings.Empty;

    public void Save(PatcherSettings settings)
    {
    }
}
