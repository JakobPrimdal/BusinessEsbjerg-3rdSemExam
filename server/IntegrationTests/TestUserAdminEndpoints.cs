using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Service.DTOs;

namespace IntegrationTests;

// Own database file and real JWT cookies, so these tests can check that a changed account
// loses access at once.
public class UserAdminApiFactory : WebApplicationFactory<Program>
{
    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin-password-123";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), "useradmin-test.db");

    public UserAdminApiFactory()
    {
        File.Delete(_dbPath);
        Environment.SetEnvironmentVariable("ConnectionStrings__Db", $"Data Source={_dbPath};Foreign Keys=True");
        Environment.SetEnvironmentVariable("Jwt__Secret", "integration-test-secret-at-least-32-characters-long");
        Environment.SetEnvironmentVariable("Jwt__Issuer", "integration-test-issuer");
        Environment.SetEnvironmentVariable("Jwt__Audience", "integration-test-audience");
        Environment.SetEnvironmentVariable("Admin__Username", AdminUsername);
        Environment.SetEnvironmentVariable("Admin__Password", AdminPassword);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (!disposing) return;
        try { File.Delete(_dbPath); } catch (IOException) { /* temp file, not important */ }
    }
}

public class TestUserAdminEndpoints(UserAdminApiFactory factory) : IClassFixture<UserAdminApiFactory>
{
    private const string Password = "password123";

    // The jwt cookie is Secure, so the client must use https
    private static readonly WebApplicationFactoryClientOptions Https = new() { BaseAddress = new Uri("https://localhost") };

    [Fact]
    public async Task GetUsers_WithoutLogin_Returns401()
    {
        var response = await factory.CreateClient(Https).GetAsync("/users/GetUsers");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetUsers_AsEmployee_Returns403()
    {
        var (_, client) = await CreateAndLoginAsync();

        var response = await client.GetAsync("/users/GetUsers");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task GetUsers_AsAdmin_ListsTheAdmin()
    {
        var admin = await AdminAsync();

        var users = await admin.GetFromJsonAsync<List<AdminUserDTO>>("/users/GetUsers");

        Assert.Contains(users!, u => u.Username == UserAdminApiFactory.AdminUsername);
    }

    [Fact]
    public async Task Deactivate_LogsTheUserOutAtOnce_AndBlocksLogin()
    {
        var admin = await AdminAsync();
        var (user, client) = await CreateAndLoginAsync();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("auth/GetMe")).StatusCode);

        var deactivate = await admin.PostAsync($"/users/Deactivate/{user.UserId}", null);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);

        // The cookie is still valid for 2 hours, but the account is not
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("auth/GetMe")).StatusCode);

        var login = await factory.CreateClient(Https)
            .PostAsJsonAsync("auth/Login", new LoginRequestDTO(user.Username, Password));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task ChangeRole_OldTokenStopsWorking_NewLoginGetsTheNewRole()
    {
        var admin = await AdminAsync();
        var (user, client) = await CreateAndLoginAsync();

        var change = await admin.PostAsJsonAsync($"/users/ChangeRole/{user.UserId}", new ChangeRoleDTO("Accountant"));
        Assert.Equal(HttpStatusCode.OK, change.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("auth/GetMe")).StatusCode);

        var again = factory.CreateClient(Https);
        var login = await again.PostAsJsonAsync("auth/Login", new LoginRequestDTO(user.Username, Password));
        var loggedIn = await login.Content.ReadFromJsonAsync<UserDTO>();
        Assert.Equal("Accountant", loggedIn!.Role.Name);

        // Give the one accountant slot back for other tests
        await admin.PostAsJsonAsync($"/users/ChangeRole/{user.UserId}", new ChangeRoleDTO("User"));
    }

    [Fact]
    public async Task Deactivate_OwnAccount_Returns400WithMessage()
    {
        var admin = await AdminAsync();
        var me = await admin.GetFromJsonAsync<UserDTO>("auth/GetMe");

        var response = await admin.PostAsync($"/users/Deactivate/{me!.UserId}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Du kan ikke ændre rolle på eller deaktivere din egen konto", json.GetProperty("detail").GetString());
    }
    
    
    [Fact]
    public async Task ChangeWorkHours_AsEmployee_Returns403()
    {
        var (user, client) = await CreateAndLoginAsync();

        var response = await client.PostAsJsonAsync("/workschedule/ChangeWorkHours", Schedule(user.UserId));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChangeWorkHours_AsAccountant_Returns200()
    {
        var admin = await AdminAsync();
        var (employee, _) = await CreateAndLoginAsync();

        var name = "acc" + Guid.NewGuid().ToString("N")[..10];
        var created = await admin.PostAsJsonAsync("auth/Register", new RegisterRequestDTO(name, Password, "Accountant"));
        created.EnsureSuccessStatusCode();
        var accountantUser = (await created.Content.ReadFromJsonAsync<UserDTO>())!;

        var accountant = factory.CreateClient(Https);
        (await accountant.PostAsJsonAsync("auth/Login", new LoginRequestDTO(name, Password))).EnsureSuccessStatusCode();

        var response = await accountant.PostAsJsonAsync("/workschedule/ChangeWorkHours", Schedule(employee.UserId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        // Give the one accountant slot back for other tests
        await admin.PostAsJsonAsync("/users/ChangeRole/" + accountantUser.UserId, new ChangeRoleDTO("User"));
    }
    
    // helpers

    private async Task<HttpClient> AdminAsync()
    {
        var client = factory.CreateClient(Https);
        var login = await client.PostAsJsonAsync("auth/Login",
            new LoginRequestDTO(UserAdminApiFactory.AdminUsername, UserAdminApiFactory.AdminPassword));
        login.EnsureSuccessStatusCode();
        return client;
    }

    // A new employee, and a client that is logged in as them
    private async Task<(UserDTO User, HttpClient Client)> CreateAndLoginAsync()
    {
        var admin = await AdminAsync();
        var username = "user" + Guid.NewGuid().ToString("N")[..10];
        var created = await admin.PostAsJsonAsync("auth/Register", new RegisterRequestDTO(username, Password, "User"));
        created.EnsureSuccessStatusCode();

        var client = factory.CreateClient(Https);
        var login = await client.PostAsJsonAsync("auth/Login", new LoginRequestDTO(username, Password));
        login.EnsureSuccessStatusCode();
        return ((await login.Content.ReadFromJsonAsync<UserDTO>())!, client);
    }
    
    private static CreateWorkHourDTO Schedule(string userId)
    {
        var day = WorkScheduleHelper.WorkDay(7.4m);
        return new CreateWorkHourDTO(userId, DateOnly.FromDateTime(DateTime.UtcNow), day, day, day, day, day);
    }
}