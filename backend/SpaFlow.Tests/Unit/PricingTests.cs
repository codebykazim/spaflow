using SpaFlow.Domain;

namespace SpaFlow.Tests.Unit;

public class PricingTests
{
    private static PriceLine Service(decimal price, int quantity = 1, bool covered = false) => new(price, quantity, true, covered);
    private static PriceLine Product(decimal price) => new(price, 1, false, false);

    [Fact]
    public void Membership_discounts_services_only_and_tax_follows_the_discount()
    {
        var bill = Pricing.Price([Service(100), Product(200)], membershipRate: 0.10m, manualDiscount: 0, taxRate: 0.20m);

        Assert.Equal((300m, 10m, 58m, 348m), (bill.Subtotal, bill.DiscountTotal, bill.TaxTotal, bill.Total));
    }

    [Fact]
    public void A_line_covered_by_a_package_costs_nothing()
    {
        var bill = Pricing.Price([Service(100, covered: true)], 0.10m, 0, 0.20m);

        Assert.Equal((100m, 100m, 0m), (bill.Subtotal, bill.DiscountTotal, bill.Total));
    }

    [Fact]
    public void A_manual_discount_is_split_so_the_cents_add_up()
    {
        var bill = Pricing.Price([Service(10), Service(10), Service(10)], 0, manualDiscount: 10, taxRate: 0);

        Assert.Equal(10m, bill.Lines.Sum(l => l.Discount));
        Assert.Equal(20m, bill.Total);
        Assert.Equal(20m, bill.Lines.Sum(l => l.LineTotal));
    }

    [Fact]
    public void Money_rounds_half_away_from_zero() =>
        Assert.Equal(0.03m, Pricing.Price([Service(0.25m)], 0, 0, 0.10m).TaxTotal);

    [Fact]
    public void A_discount_cannot_exceed_what_is_left_to_pay() =>
        Assert.Throws<AppException>(() => Pricing.Price([Service(10)], 0, 10.01m, 0));
}
