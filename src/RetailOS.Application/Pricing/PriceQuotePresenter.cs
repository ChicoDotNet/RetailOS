namespace RetailOS.Application.Pricing;

public interface IPriceQuoteView
{
    event EventHandler CalculateRequested;
    string CostText { get; }
    string MarginText { get; }
    decimal Increment { get; }
    void ShowResult(string message, bool success);
}

public sealed class PriceQuotePresenter : IDisposable
{
    private readonly IPriceQuoteView view;
    public PriceQuotePresenter(IPriceQuoteView view)
    {
        this.view = view;
        view.CalculateRequested += Calculate;
    }
    private void Calculate(object? sender, EventArgs e) => throw new NotImplementedException("I04 RED: presenter");
    public void Dispose() => view.CalculateRequested -= Calculate;
}
