using System.IO;
using System.Text.Json;
using STM32CubeMX.ChinesePatcher.Core.Services;

namespace STM32CubeMX.ChinesePatcher.Services;

public sealed class InstallationPreference(string? filePath = null)
{
    private readonly string _filePath = filePath ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "STM32CubeMX-Chinese-Patcher",
        "selected-installation.txt");

    public string? Read() => ReadPath(_filePath);

    internal string? ReadPrevious() => ReadPath(_filePath + ".previous");

    // Deliberately do not fall back to the legacy files if the queue itself cannot be read.
    internal VersionQueue? ReadQueue()
    {
        string contents;
        try { contents = File.ReadAllText(_filePath + ".queue.json"); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return null; }
        var queue = JsonSerializer.Deserialize<VersionQueue>(contents);
        if (queue is null || !IsAbsolute(queue.Current) || queue.Pool is null || queue.Pool.Any(path => !IsAbsolute(path))
            || (queue.Protected is not null && (!IsAbsolute(queue.Protected) || VersionQueue.Same(queue.Current, queue.Protected))))
            throw new InvalidDataException("版本队列无效，未更改记录。");
        return queue;
    }

    internal void SaveQueue(VersionQueue queue) => WritePath(_filePath + ".queue.json", JsonSerializer.Serialize(queue));

    private static bool IsAbsolute(string? path) => !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path);

    internal FileStream AcquireOperation()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        return new FileStream(_filePath + ".operation", FileMode.OpenOrCreate,
            FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
    }

    private static string? ReadPath(string filePath)
    {
        try
        {
            var path = File.ReadAllText(filePath).Trim();
            return Path.IsPathFullyQualified(path) ? path : null;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            AppLog.Write("WARN", $"无法读取上次选择的安装目录：{exception.Message}");
            return null;
        }
    }

    public bool Save(string path, string? previous = null)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            using var gate = new FileStream(_filePath + ".lock", FileMode.OpenOrCreate,
                FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
            if (previous is not null)
            {
                // Another window may have chosen a different installation since we opened.
                var current = Read();
                if (PatchUpgradeRecovery.IsSameInstallationPath(current, path)) return true;
                if (current is not null && Directory.Exists(current))
                {
                    WritePath(_filePath, path, _filePath + ".previous");
                    return true;
                }

                if (!PatchUpgradeRecovery.IsSameInstallationPath(previous, path))
                    WritePath(_filePath + ".previous", previous);
            }

            WritePath(_filePath, path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            AppLog.Write("WARN", $"无法记住所选安装目录：{exception.Message}");
            return false;
        }
    }

    private static void WritePath(string filePath, string value, string? backup = null)
    {
        var temporary = filePath + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temporary, value);
            if (backup is null)
            {
                File.Move(temporary, filePath, overwrite: true);
            }
            else
            {
                File.Replace(temporary, filePath, backup);
            }
        }
        finally
        {
            File.Delete(temporary);
        }
    }
}
