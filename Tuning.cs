using System.Text.Json;

namespace SE2MergeBlock;

/// <summary>Numbers to play with while the game runs: tuning.json beside the DLL, read again when it changes.</summary>
public sealed record Tuning
{
    /// <summary>Metres between two connection faces at which the blocks take hold of each other.</summary>
    public float LargeReach { get; init; } = 1f;
    public float SmallReach { get; init; } = 0.25f;
    /// <summary>Degrees the faces may be off from looking straight at each other.</summary>
    public float MaxAngle { get; init; } = 45;
    /// <summary>Metres and degrees left at which the grids become one.</summary>
    public float LargeClose { get; init; } = 0.05f;
    public float SmallClose { get; init; } = 0.03f;
    public float CloseAngle { get; init; } = 2;
    /// <summary>m/s. Ships that pass each other faster than this aren't caught.</summary>
    public float MaxCatchSpeed { get; init; } = 5;
    /// <summary>How hard the magnets correct: speed per metre (or radian) left, per second.</summary>
    public float Stiffness { get; init; } = 8;
    /// <summary>m/s and rad/s of the closing move, and how much of it may change in one tick (1/60 s).</summary>
    public float MaxPullSpeed { get; init; } = 0.75f;
    public float MaxTurnSpeed { get; init; } = 0.5f;
    public float MaxPullChange { get; init; } = 0.35f;
    public float MaxTurnChange { get; init; } = 0.05f;
    /// <summary>Seconds of pulling without getting there until the blocks let go, and until they try again.</summary>
    public float GiveUpAfter { get; init; } = 10;
    public float RetryAfter { get; init; } = 5;

    public static volatile Tuning Current = new();
    private static DateTime _read;

    /// <summary>What to log, if the file changed.</summary>
    public static string? Refresh(string file)
    {
        try
        {
            var at = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : default;
            if (at == _read)
                return null;
            _read = at;
            if (at == default)
            {
                Current = new Tuning();
                return "tuning.json is gone; back to the built-in numbers.";
            }
            var t = JsonSerializer.Deserialize<Tuning>(File.ReadAllText(file), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) ?? new Tuning();
            float[] all = [t.LargeReach, t.SmallReach, t.LargeClose, t.SmallClose, t.CloseAngle, t.MaxCatchSpeed, t.Stiffness, t.MaxPullSpeed, t.MaxTurnSpeed, t.MaxPullChange, t.MaxTurnChange, t.GiveUpAfter, t.RetryAfter, t.MaxAngle];
            if (all.Any(n => !(n > 0)) || t.MaxAngle >= 90 || t.Stiffness > 30)
                return "tuning.json holds a number that makes no sense (zero, negative or far too big); keeping the previous ones.";
            Current = t;
            return $"Tuning: {t}";
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            return $"tuning.json can't be read, keeping the previous numbers: {e.Message}";
        }
    }
}
