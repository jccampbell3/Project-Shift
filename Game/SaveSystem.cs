using System;
using System.IO;
using Godot;
using Shift.Core;

/// <summary>
/// Reads and writes the save file in Godot's <c>user://</c> folder. The JSON format and all checks live
/// in Core (<see cref="SaveSerializer"/>); this class only moves text to and from disk.
/// On Windows <c>user://</c> is <c>%APPDATA%\Godot\app_userdata\Project Shift\</c>.
/// </summary>
public static class SaveSystem
{
    /// <summary>The normal save file.</summary>
    public const string DefaultSavePath = "user://save.json";

    /// <summary>
    /// Command-line option to use another save file, for example
    /// <c>Godot.exe --path Game -- --save=user://test_save.json</c>, so tests never touch the real save.
    /// </summary>
    public const string SavePathArgument = "--save=";

    /// <summary>The save file in use: <see cref="DefaultSavePath"/> unless the command line picks another.</summary>
    public static string SavePath { get; } = ReadSavePathArgument() ?? DefaultSavePath;

    /// <summary>Real path of the save file on this computer, for log messages.</summary>
    public static string GlobalSavePath => ProjectSettings.GlobalizePath(SavePath);

    /// <summary>True when a save file exists (it may still turn out to be damaged when read).</summary>
    public static bool Exists() => File.Exists(GlobalSavePath);

    /// <summary>
    /// Copies the save to <c>save.json.old</c> (next to it), for example before a new game replaces it,
    /// so the old progress can still be recovered by hand. Does nothing if there is no save.
    /// </summary>
    public static void BackUp()
    {
        string path = GlobalSavePath;
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            File.Copy(path, path + ".old", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Couldn't back up the save: {e.Message}");
        }
    }

    /// <summary>
    /// Writes the save. The text goes to a temporary file first and is then moved over the old save,
    /// so a crash or power cut part-way through leaves the previous save in one piece.
    /// </summary>
    /// <exception cref="IOException">Thrown when the file can't be written.</exception>
    public static void Write(string json)
    {
        string path = GlobalSavePath;
        string tempPath = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        File.WriteAllText(tempPath, json);
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>
    /// Reads the save. Never throws: no file means <see cref="SaveLoadStatus.Missing"/>, and a file that
    /// can't be read or parsed means <see cref="SaveLoadStatus.Corrupted"/>. A corrupted file is copied
    /// to <c>save.json.corrupted</c> so it isn't lost when the next save overwrites it.
    /// </summary>
    public static SaveLoadResult Read()
    {
        string path = GlobalSavePath;
        if (!File.Exists(path))
        {
            return new SaveLoadResult(SaveLoadStatus.Missing, null);
        }

        SaveLoadResult result;
        try
        {
            result = SaveSerializer.FromJson(File.ReadAllText(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            result = new SaveLoadResult(SaveLoadStatus.Corrupted, null, $"The save file couldn't be read: {e.Message}");
        }

        if (result.Status == SaveLoadStatus.Corrupted)
        {
            KeepCorruptedCopy(path);
        }

        return result;
    }

    private static void KeepCorruptedCopy(string path)
    {
        try
        {
            File.Copy(path, path + ".corrupted", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Couldn't keep a copy of the corrupted save: {e.Message}");
        }
    }

    private static string? ReadSavePathArgument()
    {
        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith(SavePathArgument, StringComparison.Ordinal) && arg.Length > SavePathArgument.Length)
            {
                return arg[SavePathArgument.Length..];
            }
        }

        return null;
    }
}
