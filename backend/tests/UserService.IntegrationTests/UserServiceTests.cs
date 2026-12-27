using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using UserService.Application.Auth;
using UserService.Application.Common;
using UserService.Application.Users;

namespace UserService.IntegrationTests;

public class UserServiceTests : IAsyncLifetime
{
    private record ErrorBody(string Error, string[] Errors);

    private const string Password = "Passw0rd-1";
    private readonly UserServiceFactory _factory = new();
    private HttpClient _client = default!;

    public async Task InitializeAsync()
    {
        await _factory.InitialiseAsync();
        _client = _factory.CreateClient();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private Task<HttpResponseMessage> Register(string username, string password = Password) =>
        _client.PostAsJsonAsync("/api/auth/register", new
        {
            username, email = $"{username}@example.com", displayName = "Test User", password
        });

    private Task<HttpResponseMessage> Login(string username, string password = Password) =>
        _client.PostAsJsonAsync("/api/auth/login", new { username, password });

    private Task<HttpResponseMessage> Refresh(string refreshToken) =>
        _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });

    private static async Task<AuthResponse> Session(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private async Task<AuthResponse> SignInAsAdmin()
    {
        var session = await Session(await Login("admin", UserServiceFactory.AdminPassword));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return session;
    }

    [Fact]
    public async Task Registered_user_can_log_in_and_is_never_an_admin()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "asha", email = "asha@example.com", displayName = "Asha", password = Password, role = "Admin"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var session = await Session(await Login("asha"));
        Assert.Equal("asha", session.Username);
        Assert.Equal("User", session.Role);
    }

    [Fact]
    public async Task Register_rejects_a_weak_password_and_a_taken_username()
    {
        var weak = await Register("asha", "short");
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(3, (await weak.Content.ReadFromJsonAsync<ErrorBody>())!.Errors.Length);

        await Session(await Register("asha"));
        var taken = await Register("asha");
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(["Username is already taken."], (await taken.Content.ReadFromJsonAsync<ErrorBody>())!.Errors);
    }

    [Fact]
    public async Task Login_gives_the_same_answer_for_a_wrong_password_and_an_unknown_user()
    {
        await Session(await Register("asha"));
        var wrong = await Login("asha", "Wrong-Pass-1");
        var unknown = await Login("nobody");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await wrong.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_is_open_so_other_services_can_check_it() =>
        Assert.Equal("Healthy", await _client.GetStringAsync("/health"));

    [Fact]
    public async Task Email_addresses_are_not_open_to_people_not_even_admins()
    {
        await SignInAsAdmin();
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/users/1/contact")).StatusCode);

        _client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", UserServiceFactory.TokenWithRole("Service"));
        Assert.Contains("\"displayName\"", await _client.GetStringAsync("/api/users/1/contact"));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/users/99/contact")).StatusCode);
    }

    [Fact]
    public async Task Refresh_token_works_once()
    {
        var first = await Session(await Register("asha"));
        var second = await Session(await Refresh(first.RefreshToken));

        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(first.RefreshToken)).StatusCode);
        await Session(await Refresh(second.RefreshToken));
    }

    [Fact]
    public async Task Logout_ends_the_session()
    {
        var session = await Session(await Register("asha"));
        var logout = await _client.PostAsJsonAsync("/api/auth/logout", new { refreshToken = session.RefreshToken });

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(session.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task User_management_is_for_admins_only()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/users")).StatusCode);

        var user = await Session(await Register("asha"));
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.GetAsync("/api/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.DeleteAsync("/api/users/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _client.PutAsJsonAsync($"/api/users/{user.UserId}/role", new { role = "Admin" })).StatusCode);
    }

    [Fact]
    public async Task Signed_in_user_can_look_up_an_active_user_without_private_details()
    {
        var user = await Session(await Register("asha"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync($"/api/users/{user.UserId}")).StatusCode);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.AccessToken);
        var body = await _client.GetStringAsync($"/api/users/{user.UserId}");
        Assert.Contains("Test User", body);
        Assert.DoesNotContain("asha@example.com", body);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/users/99")).StatusCode);
    }

    [Fact]
    public async Task Admin_can_list_promote_and_deactivate_users()
    {
        var user = await Session(await Register("asha"));
        await SignInAsAdmin();

        var page = await _client.GetFromJsonAsync<PagedResult<UserDto>>("/api/users?page=1&pageSize=1");
        Assert.Equal(2, page!.Total);
        Assert.Single(page.Items);
        Assert.Equal(DateTimeKind.Utc, page.Items[0].CreatedAt.Kind);

        var promote = await _client.PutAsJsonAsync($"/api/users/{user.UserId}/role", new { role = "Admin" });
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        var promoted = await Session(await Login("asha"));
        Assert.Equal("Admin", promoted.Role);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/users/{user.UserId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("asha")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(promoted.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_lock_themselves_out()
    {
        var admin = await SignInAsAdmin();
        var demote = await _client.PutAsJsonAsync($"/api/users/{admin.UserId}/role", new { role = "User" });

        Assert.Equal(HttpStatusCode.Conflict, demote.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/api/users/{admin.UserId}")).StatusCode);
    }

    [Fact]
    public async Task Bad_role_and_unknown_user_are_rejected()
    {
        await SignInAsAdmin();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PutAsJsonAsync("/api/users/99/role", new { role = "2" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await _client.PutAsJsonAsync("/api/users/99/role", new { role = "Admin" })).StatusCode);
    }
}
