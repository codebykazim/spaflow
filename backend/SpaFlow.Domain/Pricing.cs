namespace SpaFlow.Domain;

public sealed record PriceLine(decimal UnitPrice, int Quantity, bool IsService, bool Covered);

/// <summary>LineTotal is after discount and before tax.</summary>
public sealed record PricedLine(decimal Gross, decimal Discount, decimal LineTotal, decimal Tax);

public sealed record Bill(
    IReadOnlyList<PricedLine> Lines, decimal Subtotal, decimal DiscountTotal, decimal TaxTotal, decimal Total);

public static class Pricing
{
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>What is left to pay before any manual discount and tax.</summary>
    private static decimal[] Nets(IReadOnlyList<PriceLine> lines, decimal membershipRate) => lines.Select(l =>
    {
        var gross = l.UnitPrice * l.Quantity;
        if (l.Covered) return 0m;
        return l.IsService ? gross - Round(gross * membershipRate) : gross;
    }).ToArray();

    public static decimal Discountable(IReadOnlyList<PriceLine> lines, decimal membershipRate) =>
        Nets(lines, membershipRate).Sum();

    public static Bill Price(IReadOnlyList<PriceLine> lines, decimal membershipRate, decimal manualDiscount, decimal taxRate)
    {
        var nets = Nets(lines, membershipRate);
        var payable = nets.Sum();
        if (manualDiscount < 0 || manualDiscount > payable)
            throw new AppException(ErrorKind.Rule, "sale.discount_too_large", "The discount is more than there is to pay.");

        var priced = new List<PricedLine>(lines.Count);
        decimal seen = 0, given = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            // Sharing by running total keeps the parts adding up to exactly the discount.
            seen += nets[i];
            var share = payable == 0 ? 0 : Round(manualDiscount * seen / payable) - given;
            given += share;

            var gross = lines[i].UnitPrice * lines[i].Quantity;
            var total = nets[i] - share;
            priced.Add(new PricedLine(gross, gross - total, total, Round(total * taxRate)));
        }

        var tax = priced.Sum(l => l.Tax);
        return new Bill(priced, priced.Sum(l => l.Gross), priced.Sum(l => l.Discount), tax, priced.Sum(l => l.LineTotal) + tax);
    }
}
