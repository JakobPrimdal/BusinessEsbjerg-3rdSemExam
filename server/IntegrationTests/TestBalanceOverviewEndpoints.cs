using System.Net;
using System.Net.Http.Json;
using Service.DTOs;

namespace IntegrationTests;

// Only the accountant may see every employee's balance.
// Uses ApiFactory from TestClosedDayEndpoints: the role is sent in a test header instead of a real login.
public class TestBalanceOverviewEndpoints(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Route = "holiday/GetBalanceOverview";

    [Fact]
    public async Task GetBalanceOverview_WithoutLogin_Returns401()
    {
        var response = await factory.CreateClient().GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("User")]
    [InlineData("Admin")]
    public async Task GetBalanceOverview_NotAccountant_Returns403(string role)
    {
        var response = await ClientWithRole(role).GetAsync(Route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetBalanceOverview_AsAccountant_ReturnsTheChosenYear()
    {
        var response = await ClientWithRole("Accountant").GetAsync(Route + "?year=2025");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var overview = await response.Content.ReadFromJsonAsync<BalanceOverviewDTO>();
        Assert.Equal(2025, overview!.Year);
    }

    private HttpClient ClientWithRole(string role)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        return client;
    }
}
