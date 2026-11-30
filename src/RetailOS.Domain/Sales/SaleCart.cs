namespace RetailOS.Domain.Sales;

public sealed record CartQuote(Guid ProductId, int ProductVersion, Guid PriceListId, Guid RuleId, int RuleVersion,
    string Sku, string Name, string Unit, decimal Quantity, decimal UnitPrice, bool RequiresApproval);
public sealed record CartLine(Guid Id, CartQuote Quote, decimal Discount)
{
    public decimal Gross => decimal.Round(Quote.Quantity * Quote.UnitPrice, 2, MidpointRounding.AwayFromZero);
    public decimal Net => Gross - Discount;
    public bool RequiresApproval => Quote.RequiresApproval || Gross == 0 || Discount > 0;
}
public sealed class SaleCart
{
    private readonly List<CartLine> lines = [];
    public Guid Id { get; }
    public Guid PriceListId { get; }
    /// <summary>Initializes an empty cart for the selected price list.</summary>
    public SaleCart(Guid id, Guid priceListId)
    {
        if (id == Guid.Empty || priceListId == Guid.Empty) throw new ArgumentException("Cart and price list are required.");
        Id = id; PriceListId = priceListId;
    }
    public IReadOnlyList<CartLine> Lines => lines.ToArray();
    public decimal Total => lines.Sum(x => x.Net);
    public bool RequiresApproval => lines.Any(x => x.RequiresApproval);

    // Quote quantity is the complete desired line quantity, not an increment.
    /// <summary>Adds or updates a cart line using the supplied price quote.</summary>
    public CartLine SetQuote(CartQuote quote)
    {
        ArgumentNullException.ThrowIfNull(quote);
        if (quote.ProductId == Guid.Empty || quote.ProductVersion <= 0 || quote.PriceListId != PriceListId ||
            quote.RuleId == Guid.Empty || quote.RuleVersion <= 0 || quote.Quantity <= 0 || quote.UnitPrice < 0 ||
            string.IsNullOrWhiteSpace(quote.Sku) || string.IsNullOrWhiteSpace(quote.Name) || string.IsNullOrWhiteSpace(quote.Unit))
            throw new ArgumentException("Quote is incomplete or does not belong to this cart.");
        var index = lines.FindIndex(x => x.Quote.ProductId == quote.ProductId);
        if (index < 0 && lines.Count >= 500) throw new InvalidOperationException("Cart line limit reached.");
        var line = new CartLine(index < 0 ? Guid.NewGuid() : lines[index].Id, quote, 0m);
        // Verify arithmetic before changing the cart.
        _ = lines.Where((_, i) => i != index).Sum(x => x.Net) + line.Net;
        if (index < 0) lines.Add(line); else lines[index] = line;
        return line;
    }

    /// <summary>Sets the discount on the specified cart line.</summary>
    public void SetDiscount(Guid lineId, decimal discount)
    {
        var index = lines.FindIndex(x => x.Id == lineId);
        if (index < 0) throw new KeyNotFoundException("Cart line not found.");
        var line = lines[index];
        if (discount < 0 || discount > line.Gross || decimal.Round(discount, 2) != discount)
            throw new ArgumentException("Invalid net discount.");
        lines[index] = line with { Discount = discount };
    }

    /// <summary>Removes the identified line, returning whether it existed.</summary>
    public bool Remove(Guid lineId) => lines.RemoveAll(x => x.Id == lineId) != 0;

    internal SaleCart Copy()
    {
        var copy = new SaleCart(Id, PriceListId);
        copy.lines.AddRange(lines);
        return copy;
    }
}
public sealed class CartWorkspace
{
    private readonly Guid priceListId;
    private readonly Dictionary<Guid, SaleCart> held = [];
    /// <summary>Initializes a workspace with an active cart for the selected price list.</summary>
    public CartWorkspace(Guid priceListId)
    {
        this.priceListId = priceListId;
        Current = new SaleCart(Guid.NewGuid(), priceListId);
    }
    public SaleCart Current { get; private set; }
    public IReadOnlyList<Guid> Held => held.Keys.ToArray();
    /// <summary>Suspends the active cart and returns its identifier.</summary>
    public Guid Hold()
    {
        if (Current.Lines.Count == 0) throw new InvalidOperationException("Cannot hold an empty cart.");
        if (held.Count >= 20) throw new InvalidOperationException("Held cart limit reached.");
        var id = Current.Id;
        // Clone to isolate the held cart from references previously handed to the presenter.
        var snapshot = Current.Copy();
        held.Add(id, snapshot);
        Current = new SaleCart(Guid.NewGuid(), priceListId);
        return id;
    }
    /// <summary>Completes the identified cart and resets the active workspace as applicable.</summary>
    public void Complete(Guid cartId)
    {
        if (Current.Id != cartId || Current.Lines.Count == 0) throw new InvalidOperationException("No matching active cart.");
        Current = new SaleCart(Guid.NewGuid(), priceListId);
    }
    /// <summary>Restores a previously suspended cart when available.</summary>
    public bool Resume(Guid cartId)
    {
        if (Current.Lines.Count != 0 || !held.Remove(cartId, out var cart)) return false;
        Current = cart;
        return true;
    }
}
