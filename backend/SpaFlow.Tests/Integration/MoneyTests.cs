using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using static SpaFlow.Tests.Integration.BookingSpa;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

internal static class Till
{
    public static object ServiceItem(int serviceId, int? appointmentId = null, int? packagePurchaseId = null) =>
        new { type = "Service", id = serviceId, quantity = 1, appointmentId, packagePurchaseId };

    public static object Item(string type, int id) => new { type, id, quantity = 1 };

    public static Task<int> Sale(this BookingSpa spa, params object[] items) =>
        spa.Spa.Create("/api/transactions", new { guestId = spa.Guest, items, discount = 0m });

    public static async Task<HttpResponseMessage> Pay(this BookingSpa spa, int sale, string? key = null, decimal? amount = null)
    {
        var total = amount ?? (await spa.Spa.Get($"/api/transactions/{sale}")).GetProperty("total").GetDecimal();
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/transactions/{sale}/pay")
        {
            Content = JsonContent.Create(new { method = "Card", amount = total }),
        };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return await spa.Client.SendAsync(request);
    }

    public static async Task Paid(this BookingSpa spa, int sale)
    {
        var response = await spa.Pay(sale);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    public static Task<int> Package(this BookingSpa spa, int sessions) => spa.Spa.Create("/api/packages",
        new { name = $"{sessions} sessions {Guid.NewGuid():N}", serviceId = spa.Ids.Service, sessionCount = sessions, price = 4000m, validityDays = 90 });

    public static async Task<JsonElement> FirstPackage(this BookingSpa spa) =>
        (await spa.Spa.Get($"/api/guests/{spa.Guest}/packages"))[0];
}

public class MoneyTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private async Task<(ApiFactory, BookingSpa)> NewSpa(decimal taxRate = 0.10m)
    {
        var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        (await spa.Client.PutAsJsonAsync("/api/settings/tenant", new
        {
            name = "Spa", timeZoneId = "Asia/Karachi", currencyCode = "PKR", taxRate, maxStaffDiscountRate = 0.10m,
        })).EnsureSuccessStatusCode();
        return (factory, spa);
    }

    private async Task<int> Payments(BookingSpa spa, int sale)
    {
        await using var connection = new SqlConnection(db.ConnectionString);
        return await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Payments WHERE TransactionId = @sale", new { sale });
    }

    [Fact]
    public async Task The_server_prices_the_sale_and_accepts_no_prices_from_the_client()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;

        var quote = await spa.Client.PostAsJsonAsync("/api/transactions/quote",
            new { guestId = spa.Guest, items = new[] { Till.ServiceItem(spa.Ids.Service) }, discount = 0 });
        var smuggled = await spa.Client.PostAsJsonAsync("/api/transactions/quote",
            new { guestId = spa.Guest, items = new[] { new { type = "Service", id = spa.Ids.Service, quantity = 1, unitPrice = 1 } }, discount = 0 });
        var body = await quote.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(1500.50m, body.GetProperty("subtotal").GetDecimal());
        Assert.Equal(150.05m, body.GetProperty("taxTotal").GetDecimal());
        Assert.Equal(1650.55m, body.GetProperty("total").GetDecimal());
        Assert.Equal(HttpStatusCode.BadRequest, smuggled.StatusCode);
    }

    [Fact]
    public async Task Retrying_a_payment_never_charges_twice()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var sale = await spa.Sale(Till.ServiceItem(spa.Ids.Service));

        var parallel = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => spa.Pay(sale, "same-key")));
        var retry = await spa.Pay(sale, "same-key");
        var another = await spa.Pay(sale, "other-key");

        Assert.All(parallel.Append(retry), r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(HttpStatusCode.Conflict, another.StatusCode);
        Assert.Equal(1, await Payments(spa, sale));
    }

    [Fact]
    public async Task Different_keys_in_parallel_still_take_one_payment_and_the_amount_must_match()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var sale = await spa.Sale(Till.ServiceItem(spa.Ids.Service));

        var wrong = await spa.Pay(sale, amount: 1);
        var parallel = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => spa.Pay(sale)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrong.StatusCode);
        Assert.Equal(1, parallel.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(1, await Payments(spa, sale));
    }

    [Fact]
    public async Task A_package_session_pays_for_an_appointment_and_the_last_one_cannot_be_spent_twice()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        await spa.Paid(await spa.Sale(Till.Item("Package", await spa.Package(1))));
        var purchase = (await spa.FirstPackage()).GetProperty("id").GetInt32();
        var first = await spa.Sale(Till.ServiceItem(spa.Ids.Service, await spa.Booked(At(10)), purchase));
        var second = await spa.Sale(Till.ServiceItem(spa.Ids.Service, await spa.Booked(At(12)), purchase));

        var results = await Task.WhenAll(spa.Pay(first), spa.Pay(second));

        Assert.Equal(1, results.Count(r => r.IsSuccessStatusCode));
        Assert.Equal(0, (await spa.FirstPackage()).GetProperty("sessionsLeft").GetInt32());
    }

    [Fact]
    public async Task An_appointment_is_billed_once()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var appointment = await spa.Booked(At(10));
        var first = await spa.Sale(Till.ServiceItem(spa.Ids.Service, appointment));
        var second = await spa.Sale(Till.ServiceItem(spa.Ids.Service, appointment));

        await spa.Paid(first);

        Assert.Equal(HttpStatusCode.Conflict, (await spa.Pay(second)).StatusCode);
    }

    [Fact]
    public async Task A_paid_membership_discounts_later_services()
    {
        var (factory, spa) = await NewSpa(taxRate: 0);
        await using var _f = factory;
        var plan = await spa.Spa.Create("/api/membership-plans",
            new { name = "Gold", price = 5000m, durationDays = 30, serviceDiscountRate = 0.20m, benefitsText = "" });

        await spa.Paid(await spa.Sale(Till.Item("Membership", plan)));
        var sale = await spa.Sale(Till.ServiceItem(spa.Ids.Service));

        Assert.Equal(1200.40m, (await spa.Spa.Get($"/api/transactions/{sale}")).GetProperty("total").GetDecimal());
        Assert.Equal("Active", (await spa.Spa.Get($"/api/guests/{spa.Guest}/memberships"))[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Refunds_reverse_benefits_and_are_blocked_once_sessions_are_used()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var packageSale = await spa.Sale(Till.Item("Package", await spa.Package(2)));
        await spa.Paid(packageSale);
        var purchase = (await spa.FirstPackage()).GetProperty("id").GetInt32();
        var redemption = await spa.Sale(Till.ServiceItem(spa.Ids.Service, await spa.Booked(At(10)), purchase));
        await spa.Paid(redemption);
        Task<HttpResponseMessage> Refund(int sale) => spa.Client.PostAsync($"/api/transactions/{sale}/refund", null);

        var blocked = await Refund(packageSale);
        var undoRedemption = await Refund(redemption);
        var sessions = (await spa.FirstPackage()).GetProperty("sessionsLeft").GetInt32();
        var undoPackage = await Refund(packageSale);
        var twice = await Refund(packageSale);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, undoRedemption.StatusCode);
        Assert.Equal(2, sessions);
        Assert.Equal(HttpStatusCode.NoContent, undoPackage.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.Equal(0, (await spa.Spa.Get($"/api/guests/{spa.Guest}/packages")).GetArrayLength());
        await using var connection = new SqlConnection(db.ConnectionString);
        Assert.Equal(0m, await connection.ExecuteScalarAsync<decimal>(
            "SELECT SUM(Amount) FROM dbo.Payments WHERE TenantId = @TenantId", spa.Spa.Account));
    }

    [Fact]
    public async Task Receptionists_are_limited_in_discounts_and_cannot_refund()
    {
        var (factory, spa) = await NewSpa(taxRate: 0);
        await using var _f = factory;
        var login = await CreateUser(db, "Receptionist", spa.Spa.Account.TenantId);
        var desk = factory.CreateSecureClient();
        await SignIn(desk, login);
        object Sale(decimal discount) => new { guestId = spa.Guest, items = new[] { Till.ServiceItem(spa.Ids.Service) }, discount };

        var within = await desk.PostAsJsonAsync("/api/transactions", Sale(150));
        var over = await desk.PostAsJsonAsync("/api/transactions", Sale(200));
        var admin = await spa.Client.PostAsJsonAsync("/api/transactions", Sale(200));
        var refund = await desk.PostAsync("/api/transactions/1/refund", null);

        Assert.Equal(HttpStatusCode.Created, within.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, over.StatusCode);
        Assert.Equal(HttpStatusCode.Created, admin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, refund.StatusCode);
    }

    [Fact]
    public async Task A_cancelled_sale_cannot_be_paid_and_another_guests_package_cannot_be_used()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var sale = await spa.Sale(Till.ServiceItem(spa.Ids.Service));
        await spa.Paid(await spa.Sale(Till.Item("Package", await spa.Package(3))));
        var purchase = (await spa.FirstPackage()).GetProperty("id").GetInt32();
        var other = await spa.Spa.Create("/api/guests", new { firstName = "O", lastName = "G", phone = "9" });

        var theirs = await spa.Spa.Create("/api/appointments", spa.Request(At(14), guest: other));
        var cancelled = await spa.Client.PostAsync($"/api/transactions/{sale}/cancel", null);
        var stolen = await spa.Client.PostAsJsonAsync("/api/transactions",
            new { guestId = other, items = new[] { Till.ServiceItem(spa.Ids.Service, theirs, purchase) }, discount = 0 });

        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await spa.Pay(sale)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, stolen.StatusCode);
    }
}
