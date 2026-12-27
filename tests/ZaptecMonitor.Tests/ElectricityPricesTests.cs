using System.Globalization;
using System.Net;
using System.Net.Http;
using Stromligning;

namespace ZaptecMonitor.Tests;

public class ElectricityPricesTests
{
    private static readonly DateTimeOffset From = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly PriceSettings Settings = new() { SupplierId = "grid & co", ProductId = "p1" };

    private static string Prices(params (int Hour, double Value)[] points) =>
        "{ \"priceArea\": \"DK2\", \"prices\": [" + string.Join(",", points.Select(p => string.Create(CultureInfo.InvariantCulture,
            $"{{ \"date\": \"{From.AddHours(p.Hour):yyyy-MM-ddTHH:mm:ssZ}\", \"price\": {{ \"value\": {p.Value}, \"vat\": {p.Value * 0.25}, \"total\": {p.Value * 1.25} }} }}"))) + "] }";

    private static StromligningClient Client(FakeHttp http) => new(new HttpClient(http));

    [Theory]
    [InlineData(true, 2.5)]
    [InlineData(false, 2)]
    public async Task Prices_are_per_local_hour_with_or_without_vat(bool vat, double expected)
    {
        var http = new FakeHttp(_ => FakeHttp.Json(Prices((5, 2))));
        var (prices, area) = await ElectricityPrices.GetHourlyAsync(Client(http),
            new() { SupplierId = "x", IncludeVat = vat }, From, From.AddDays(1));

        Assert.Equal("DK2", area);
        Assert.Equal(expected, prices[From.AddHours(5).ToLocalTime().DateTime], 6);
    }

    [Fact]
    public async Task A_long_period_is_fetched_in_parts_without_overlap()
    {
        var http = new FakeHttp(_ => FakeHttp.Json(Prices()));
        await ElectricityPrices.GetHourlyAsync(Client(http), Settings, From, From.AddDays(40));

        Assert.Equal(2, http.Requests.Count);
        Assert.Contains("supplierId=grid%20%26%20co", http.Requests[0].Url);
        Assert.Contains("to=2026-01-31T23%3A59%3A59Z", http.Requests[0].Url);
        Assert.Contains("from=2026-02-01T00%3A00%3A00Z", http.Requests[1].Url);
        Assert.DoesNotContain("customerGroupId", http.Requests[0].Url);
    }

    [Theory]
    [InlineData("""{ "error": "Unknown supplier" }""", "Unknown supplier")]
    [InlineData("<html>", "<html>")]
    [InlineData("", "(empty response)")]
    public async Task An_error_carries_the_servers_message(string body, string message)
    {
        var error = await Assert.ThrowsAsync<StromligningApiException>(() =>
            Client(new FakeHttp(_ => FakeHttp.Json(body, HttpStatusCode.BadRequest))).GetCompaniesAsync(CancellationToken.None));
        Assert.EndsWith(message, error.Message);
        Assert.Equal(HttpStatusCode.BadRequest, error.StatusCode);
    }

    [Fact]
    public void Fixed_price_products_have_no_hourly_price()
    {
        var company = new Company { Products = [new() { Id = "a", ProductType = "Fixed" }, new() { Id = "b", ProductType = "spot" }] };
        Assert.Equal(["b"], company.SpotProducts.Select(p => p.Id));
    }
}
