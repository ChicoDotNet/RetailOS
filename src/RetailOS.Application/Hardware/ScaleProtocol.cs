using System.Globalization;
using System.Text.RegularExpressions;

namespace RetailOS.Application.Hardware;

public enum ScaleStatus { StableNet, Unstable, Overload, Unsupported, Invalid }
public sealed record ScaleFrame(ScaleStatus Status, decimal? Kilograms);

/// <summary>Explicit synthetic diagnostic profile only; not a certified manufacturer's protocol.</summary>
public static class ScaleProtocol
{
    private static readonly Regex Frame = new(@"\A(ST|US|OL),(NT|GS),\+([0-9]{1,9}(?:\.[0-9]{1,6})?)(kg|g)\z", RegexOptions.CultureInvariant);
    /// <summary>Parses a scale frame and reports whether it contains a valid weight.</summary>
    public static ScaleFrame Parse(string? frame)
    {
        if (string.IsNullOrWhiteSpace(frame) || frame.Length > 64) return new(ScaleStatus.Invalid, null);
        var match = Frame.Match(frame.TrimEnd('\r', '\n'));
        if (!match.Success || !decimal.TryParse(match.Groups[3].Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            return new(ScaleStatus.Invalid, null);
        if (match.Groups[1].Value == "OL") return new(ScaleStatus.Overload, null);
        if (match.Groups[1].Value == "US") return new(ScaleStatus.Unstable, null);
        if (match.Groups[2].Value != "NT") return new(ScaleStatus.Unsupported, null);
        return new(ScaleStatus.StableNet, match.Groups[4].Value == "g" ? value / 1000m : value);
    }
}

public sealed class ScaleCapture
{
    private readonly decimal capacityKg;
    private readonly TimeProvider time;
    private readonly TimeSpan maxAge;
    private readonly object gate = new();
    private decimal? weight;
    private long timestamp;
    /// <summary>Initializes scale capture with capacity, clock and maximum reading age.</summary>
    public ScaleCapture(decimal capacityKg, TimeProvider? clock = null, TimeSpan? maxAge = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacityKg);
        this.capacityKg = capacityKg;
        time = clock ?? TimeProvider.System;
        this.maxAge = maxAge ?? TimeSpan.FromSeconds(2);
        if (this.maxAge <= TimeSpan.Zero || this.maxAge > TimeSpan.FromSeconds(30))
            throw new ArgumentOutOfRangeException(nameof(maxAge));
    }

    /// <summary>Processes a scale frame and updates the latest eligible reading.</summary>
    public ScaleFrame Observe(string? frame)
    {
        lock (gate)
        {
            weight = null;
            var result = ScaleProtocol.Parse(frame);
            if (result.Kilograms is not { } kg || result.Status != ScaleStatus.StableNet) return result;
            if (kg > capacityKg) return new(ScaleStatus.Overload, null);
            if (kg > 0) { weight = kg; timestamp = time.GetTimestamp(); }
            return result;
        }
    }

    /// <summary>Returns a stable, fresh weight or null when no eligible reading exists.</summary>
    public decimal? ReadStableWeight()
    {
        lock (gate)
        {
            if (weight is null) return null;
            var elapsed = time.GetElapsedTime(timestamp, time.GetTimestamp());
            if (elapsed < TimeSpan.Zero || elapsed > maxAge) weight = null;
            return weight;
        }
    }
}
