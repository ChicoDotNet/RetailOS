namespace RetailOS.Domain.Sales;

public sealed record CartQuote(Guid ProductId, int ProductVersion, Guid PriceListId, Guid RuleId, int RuleVersion,
    string Sku, string Name, string Unit, decimal Quantity, decimal UnitPrice, bool RequiresApproval);
public sealed record CartLine(Guid Id, CartQuote Quote, decimal Discount)
{
    public decimal Gross => throw new NotImplementedException("I09 RED");
    public decimal Net => throw new NotImplementedException("I09 RED");
    public bool RequiresApproval => throw new NotImplementedException("I09 RED");
}
public sealed class SaleCart(Guid id, Guid priceListId)
{
    public Guid Id => id;
    public Guid PriceListId => priceListId;
    public IReadOnlyList<CartLine> Lines => throw new NotImplementedException("I09 RED");
    public decimal Total => throw new NotImplementedException("I09 RED");
    public bool RequiresApproval => throw new NotImplementedException("I09 RED");
    public CartLine SetQuote(CartQuote quote) => throw new NotImplementedException("I09 RED");
    public void SetDiscount(Guid lineId, decimal discount) => throw new NotImplementedException("I09 RED");
    public bool Remove(Guid lineId) => throw new NotImplementedException("I09 RED");
}
public sealed class CartWorkspace(Guid priceListId)
{
    public SaleCart Current => throw new NotImplementedException("I09 RED");
    public IReadOnlyList<Guid> Held => throw new NotImplementedException("I09 RED");
    public Guid Hold() => throw new NotImplementedException("I09 RED");
    public bool Resume(Guid cartId) => throw new NotImplementedException("I09 RED");
}
