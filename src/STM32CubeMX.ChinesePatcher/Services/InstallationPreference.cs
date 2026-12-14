using System.IO;

namespace STM32CubeMX.ChinesePatcher.Services;

public sealed class InstallationPreference(string? filePath = null)
{
    private readonly string _filePath = filePath ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "STM32CubeMX-Chinese-Patcher",
        "selected-installation.txt");

    public string? Read() => ReadPath(_filePath);

    internal string? ReadPrevious() => ReadPath(_filePath + ".previous");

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
            if (previous is not null && !string.Equals(previous, path, StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(Read(), previous, StringComparison.OrdinalIgnoreCase))
                {
                    WritePath(_filePath, path, _filePath + ".previous");
                    return true;
                }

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
