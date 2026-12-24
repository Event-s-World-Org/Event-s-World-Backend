using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using EventsWorld.IntegrationTests.Auth;
using EventsWorld.IntegrationTests.Infrastructure;
using Npgsql;

namespace EventsWorld.IntegrationTests.Database;

/// <summary>
/// Two-level authorization (ADR-0004): global role and status from <c>accounts.users</c>, event role
/// from <c>events.event_members</c>. The fixture reads them on every request (no cache).
/// </summary>
[Collection(DatabaseTestGroup.Name)]
public sealed class AuthorizationTests(PostgresFixture database)
{
    [Fact]
    public async Task UserWithoutProfile_CanUseMeEndpoints()
    {
        var userId = Guid.NewGuid();

        using var response = await GetAsync(TestEndpoints.WhoAmI, userId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(userId, body.GetProperty("userId").GetGuid());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("globalRole").ValueKind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EmailVerified_ComesFromTheTokenClaim(bool verified)
    {
        var userId = await CreateUserAsync();

        using var response = await GetAsync(TestEndpoints.WhoAmI, userId, emailVerified: verified);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(verified, body.GetProperty("emailVerified").GetBoolean());
    }

    [Fact]
    public async Task GlobalRole_ComesFromTheDatabase_NotFromTheToken()
    {
        var userId = await CreateUserAsync();
        var token = TestTokens.User(userId, configure: claims =>
        {
            claims["role"] = "super_admin";
            claims["app_metadata"] = new Dictionary<string, object> { ["global_role"] = "super_admin" };
        });

        using var client = database.Api.CreateClient();
        using var whoAmI = await AuthenticationTests.SendAsync(client, HttpMethod.Get, TestEndpoints.WhoAmI, token);
        using var admin = await AuthenticationTests.SendAsync(client, HttpMethod.Get, TestEndpoints.AdminPing, token);

        var body = await whoAmI.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("User", body.GetProperty("globalRole").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        Assert.Equal("auth.forbidden", await AuthenticationTests.ReadCodeAsync(admin));
    }

    [Fact]
    public async Task SuperAdmin_CanUseAdminEndpoints()
    {
        var userId = await CreateUserAsync(globalRole: "super_admin");

        using var response = await GetAsync(TestEndpoints.AdminPing, userId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedByFallbackPolicy_NeedsAnActiveUser()
    {
        var userId = await CreateUserAsync();

        using var response = await GetAsync(TestEndpoints.RootProtected, userId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SuspendedUser_Gets403_ImmediatelyAfterSuspension_OnEveryEndpoint()
    {
        var userId = await CreateUserAsync(globalRole: "super_admin");
        var eventId = Guid.NewGuid();
        await AddMemberAsync(eventId, userId, "organizer");

        using (var before = await GetAsync(TestEndpoints.WhoAmI, userId))
        {
            Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        }

        await ExecuteAsync(
            "UPDATE accounts.users SET status = 'suspended', suspension_reason = 'test' WHERE id = @id",
            new NpgsqlParameter("id", userId));

        foreach (var path in new[]
                 {
                     TestEndpoints.WhoAmI,
                     TestEndpoints.AdminPing,
                     TestEndpoints.RootProtected,
                     TestEndpoints.EventOrganizerOnly(eventId),
                 })
        {
            using var response = await GetAsync(path, userId);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("accounts.suspended", await AuthenticationTests.ReadCodeAsync(response));
        }
    }

    [Fact]
    public async Task NonMember_Gets403_OnEveryEndpointOfTheEvent()
    {
        var userId = await CreateUserAsync();
        var eventId = Guid.NewGuid();
        await AddMemberAsync(eventId, await CreateUserAsync(), "organizer");

        foreach (var path in new[]
                 {
                     TestEndpoints.EventMembersArea(eventId),
                     TestEndpoints.EventOrganizerOnly(eventId),
                     TestEndpoints.EventDashboard(eventId),
                     TestEndpoints.EventMembersArea(Guid.NewGuid()),
                 })
        {
            using var response = await GetAsync(path, userId);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.Equal("auth.forbidden", await AuthenticationTests.ReadCodeAsync(response));
        }
    }

    [Fact]
    public async Task Organizer_CanUseEveryEndpointOfTheirEvent_AndNoOtherEvent()
    {
        var userId = await CreateUserAsync();
        var eventId = Guid.NewGuid();
        await AddMemberAsync(eventId, userId, "organizer");

        foreach (var path in new[]
                 {
                     TestEndpoints.EventMembersArea(eventId),
                     TestEndpoints.EventOrganizerOnly(eventId),
                     TestEndpoints.EventDashboard(eventId),
                 })
        {
            using var response = await GetAsync(path, userId);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var otherEvent = await GetAsync(TestEndpoints.EventMembersArea(Guid.NewGuid()), userId);
        Assert.Equal(HttpStatusCode.Forbidden, otherEvent.StatusCode);
    }

    [Fact]
    public async Task CoAdmin_IsAMember_ButNotAnOrganizer()
    {
        var userId = await CreateUserAsync();
        var eventId = Guid.NewGuid();
        await AddMemberAsync(eventId, userId, "co_admin");

        using var members = await GetAsync(TestEndpoints.EventMembersArea(eventId), userId);
        using var organizerOnly = await GetAsync(TestEndpoints.EventOrganizerOnly(eventId), userId);

        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, organizerOnly.StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_CanReadAnEventDashboard_ButNeverWrite()
    {
        var superAdmin = await CreateUserAsync(globalRole: "super_admin");
        var eventId = Guid.NewGuid();
        await AddMemberAsync(eventId, await CreateUserAsync(), "organizer");
        using var client = database.Api.CreateClient();
        var token = TestTokens.User(superAdmin);

        using var read = await AuthenticationTests.SendAsync(client, HttpMethod.Get, TestEndpoints.EventDashboard(eventId), token);
        using var write = await AuthenticationTests.SendAsync(client, HttpMethod.Post, TestEndpoints.EventDashboard(eventId), token);
        using var organizerOnly = await AuthenticationTests.SendAsync(client, HttpMethod.Get, TestEndpoints.EventOrganizerOnly(eventId), token);

        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, write.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, organizerOnly.StatusCode);
    }

    private async Task<HttpResponseMessage> GetAsync(string path, Guid userId, bool emailVerified = true)
    {
        using var client = database.Api.CreateClient();
        return await AuthenticationTests.SendAsync(client, HttpMethod.Get, path, TestTokens.User(userId, emailVerified));
    }

    private async Task<Guid> CreateUserAsync(string globalRole = "user")
    {
        var userId = Guid.NewGuid();
        await ExecuteAsync(
            """
            INSERT INTO accounts.users (id, first_names, last_names, email, birth_date, global_role)
            VALUES (@id, 'Ana', 'Pérez', @email, DATE '1990-01-01', @role)
            """,
            new NpgsqlParameter("id", userId),
            new NpgsqlParameter("email", $"user-{userId:N}@example.com"),
            new NpgsqlParameter("role", globalRole));
        return userId;
    }

    private Task AddMemberAsync(Guid eventId, Guid userId, string role) =>
        ExecuteAsync(
            "INSERT INTO events.event_members (event_id, user_id, role) VALUES (@event, @user, @role)",
            new NpgsqlParameter("event", eventId),
            new NpgsqlParameter("user", userId),
            new NpgsqlParameter("role", role));

    private async Task ExecuteAsync(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = await PostgresFixture.OpenAsync(database.AppConnectionString);
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }
}
