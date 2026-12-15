namespace ImmichFrame.Core.Models;

/// <summary>How the next picture is chosen from the asset library.</summary>
public static class ImageOrderMode
{
    /// <summary>Any asset, as returned by Immich's random search (the old behavior).</summary>
    public const string Random = "random";

    /// <summary>Walk the library in chronological order, one asset after another.</summary>
    public const string Sequential = "sequential";

    /// <summary>Shuffle each batch and then play it one asset after another.</summary>
    public const string Shuffle = "shuffle";

    public static readonly string[] All = [Random, Sequential, Shuffle];

    public static bool IsValid(string? value) =>
        All.Contains(value ?? string.Empty, StringComparer.OrdinalIgnoreCase);

    public static bool IsOrdered(string? value) =>
        string.Equals(value, Sequential, StringComparison.OrdinalIgnoreCase)
        || IsShuffle(value);

    public static bool IsShuffle(string? value) =>
        string.Equals(value, Shuffle, StringComparison.OrdinalIgnoreCase);
}
