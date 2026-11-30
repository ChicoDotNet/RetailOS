using System.Globalization;
using RetailOS.Domain.Pricing;

namespace RetailOS.Application.Pricing;

public interface IPriceQuoteView
{
    event EventHandler? CalculateRequested;
    string CostText { get; }
    string MarginText { get; }
    decimal Increment { get; }
    /// <summary>Displays the outcome of a price calculation.</summary>
    void ShowResult(string message, bool success);
}

public sealed class PriceQuotePresenter : IDisposable
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");
    private const NumberStyles Style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign
        | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
    private readonly IPriceQuoteView view;

    /// <summary>Connects price-calculation events to the supplied view.</summary>
    public PriceQuotePresenter(IPriceQuoteView view)
    {
        this.view = view;
        view.CalculateRequested += Calculate;
    }

    private void Calculate(object? sender, EventArgs e)
    {
        if (!decimal.TryParse(view.CostText, Style, Culture, out var cost)
            || !decimal.TryParse(view.MarginText, Style, Culture, out var margin))
        {
            view.ShowResult("Ingresa costo y margen válidos.", false);
            return;
        }
        try
        {
            var value = MarginPrice.Calculate(cost, margin / 100m, view.Increment);
            view.ShowResult($"Precio sugerido: {value.ToString("C2", Culture)}", true);
        }
        catch (ArgumentOutOfRangeException)
        {
            view.ShowResult("Costo no negativo, margen de 0 a menos de 100% y redondeo positivo.", false);
        }
        catch (OverflowException)
        {
            view.ShowResult("El importe excede el rango admitido.", false);
        }
    }

    /// <summary>Unsubscribes the presenter from the view's calculation event.</summary>
    public void Dispose() => view.CalculateRequested -= Calculate;
}
