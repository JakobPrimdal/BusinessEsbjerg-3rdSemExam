using System.Net;
using System.Net.Http.Json;
using Service.DTOs;

namespace IntegrationTests;

// Only the accountant may see the pending holiday requests.
// Uses ApiFactory from TestClosedDayEndpoints: the role is sent in a test header instead of a real login.
public class TestPendingRequestEndpoints(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Route = "holiday/GetPendingRequests";

    [Fact]
    public async Task GetPendingRequests_WithoutLogin_Returns401()
    {
        var response = await factory.CreateClient().GetAsync(Route);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("User")]
    [InlineData("Admin")]
    public async Task GetPendingRequests_NotAccountant_Returns403(string role)
    {
        var response = await ClientWithRole(role).GetAsync(Route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetPendingRequests_AsAccountant_ReturnsTheList()
    {
        var response = await ClientWithRole("Accountant").GetAsync(Route);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(await response.Content.ReadFromJsonAsync<List<PendingHolidayRequestDTO>>());
    }

    private HttpClient ClientWithRole(string role)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        return client;
    }
}