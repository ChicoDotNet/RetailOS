namespace RetailOS.Application.Hardware;

public enum ScaleStatus { StableNet, Unstable, Overload, Unsupported, Invalid }
public sealed record ScaleFrame(ScaleStatus Status, decimal? Kilograms);

public static class ScaleProtocol
{
    public static ScaleFrame Parse(string? frame) => throw new NotImplementedException("I10 RED");
}

public sealed class ScaleCapture(decimal capacityKg, TimeProvider? clock = null, TimeSpan? maxAge = null)
{
    public ScaleFrame Observe(string? frame) => throw new NotImplementedException("I10 RED");
    public decimal? ReadStableWeight() => throw new NotImplementedException("I10 RED");
}
