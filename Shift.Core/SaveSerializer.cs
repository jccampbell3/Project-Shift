using System.Text.Json;

namespace Shift.Core;

/// <summary>What happened when a save was read.</summary>
public enum SaveLoadStatus
{
    /// <summary>The save was read and <see cref="SaveLoadResult.Data"/> holds it.</summary>
    Loaded,

    /// <summary>There was no save (no file, or an empty one). Start a new game.</summary>
    Missing,

    /// <summary>The save couldn't be read. Start a new game; <see cref="SaveLoadResult.Error"/> says why.</summary>
    Corrupted,
}

/// <summary>The result of <see cref="SaveSerializer.FromJson"/>. <see cref="Data"/> is set only when loaded.</summary>
public sealed record SaveLoadResult(SaveLoadStatus Status, SaveData? Data, string? Error = null);

/// <summary>
/// Turns a <see cref="SaveData"/> into JSON text and back. Reading never throws: a missing, damaged or
/// newer-version save comes back as <see cref="SaveLoadStatus.Missing"/> or
/// <see cref="SaveLoadStatus.Corrupted"/> so the game can start fresh.
/// This class has no Godot references; the game decides where the text is stored.
/// </summary>
public static class SaveSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>Writes the save as indented JSON.</summary>
    public static string ToJson(SaveData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return JsonSerializer.Serialize(data, Options);
    }

    /// <summary>Reads a save from JSON text. Null or blank text means there is no save.</summary>
    public static SaveLoadResult FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SaveLoadResult(SaveLoadStatus.Missing, null);
        }

        SaveData? data;
        try
        {
            data = JsonSerializer.Deserialize<SaveData>(json, Options);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException or ArgumentException)
        {
            return Corrupted($"The save isn't valid JSON: {e.Message}");
        }

        if (data is null)
        {
            return Corrupted("The save is empty (null).");
        }

        if (data.Version < 1 || data.Version > SaveData.CurrentVersion)
        {
            return Corrupted($"The save has version {data.Version}, but this game reads versions 1 to {SaveData.CurrentVersion}.");
        }

        return new SaveLoadResult(SaveLoadStatus.Loaded, data);
    }

    private static SaveLoadResult Corrupted(string error) => new(SaveLoadStatus.Corrupted, null, error);
}
