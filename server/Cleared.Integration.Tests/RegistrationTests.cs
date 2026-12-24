using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Cleared.Application.Auth;
using Cleared.Application.Customers;
using Cleared.Application.Tenants;
using Cleared.Domain.Tenancy;
using Cleared.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cleared.Integration.Tests;

[Collection(ApiCollection.Name)]
public class RegistrationTests(ClearedApiFactory factory)
{
    private const string _password = "Integration-Tests-1!";

    [Fact]
    public async Task Registering_creates_the_company_and_signs_in_its_owner()
    {
        using var client = factory.CreateAnonymousClient();
        var company = $"Registration Co {Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration(company, NewEmail(), _password), ApiJson.Options);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var tenant = await client.GetFromJsonAsync<TenantResponse>("/api/v1/tenants/me", ApiJson.Options);
        Assert.Equal(company, tenant!.CompanyName);
    }

    [Fact]
    public async Task Naming_someone_elses_tenant_id_does_not_put_you_in_their_company()
    {
        var victim = await factory.CreateTenantAsync();
        var created = await victim.Client.PostAsJsonAsync(
            "/api/v1/customers", new CreateCustomerRequest("Victim Customer", null, null, null, null), ApiJson.Options);
        created.EnsureSuccessStatusCode();

        using var attacker = factory.CreateAnonymousClient();
        var response = await attacker.PostAsJsonAsync(
            "/api/v1/auth/register",
            new
            {
                tenantId = victim.TenantId,
                company = new { companyName = $"Attacker Co {Guid.NewGuid():N}", vatStatus = "NotRegistered" },
                email = NewEmail(),
                password = _password,
            },
            ApiJson.Options);
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options))!;
        attacker.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var attackerTenant = await attacker.GetFromJsonAsync<TenantResponse>("/api/v1/tenants/me", ApiJson.Options);
        var attackerCustomers = await attacker.GetFromJsonAsync<List<CustomerResponse>>(
            "/api/v1/customers", ApiJson.Options);

        Assert.NotEqual(victim.TenantId, attackerTenant!.Id);
        Assert.Empty(attackerCustomers!);
    }

    [Fact]
    public async Task A_request_without_a_company_is_rejected()
    {
        using var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { tenantId = Guid.NewGuid(), email = NewEmail(), password = _password },
            ApiJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_standalone_tenant_endpoint_no_longer_exists()
    {
        var company = new RegisterTenantRequest("Sneaky Co", VatStatus.NotRegistered, null, null, null);

        // Default deny answers an anonymous caller with 401 before routing says anything.
        using var anonymous = factory.CreateAnonymousClient();
        var anonymousResponse = await anonymous.PostAsJsonAsync("/api/v1/tenants", company, ApiJson.Options);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        // A signed-in user gets past that, and finds the route is gone.
        var owner = await factory.CreateTenantAsync();
        var ownerResponse = await owner.Client.PostAsJsonAsync("/api/v1/tenants", company, ApiJson.Options);
        Assert.Equal(HttpStatusCode.NotFound, ownerResponse.StatusCode);
    }

    [Fact]
    public async Task A_duplicate_email_is_rejected_and_leaves_no_company_behind()
    {
        var existing = await factory.CreateTenantAsync();
        using var client = factory.CreateAnonymousClient();
        var company = $"Orphan Co {Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration(company, existing.Email, _password), ApiJson.Options);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await CompanyExistsAsync(company));
        Assert.Equal("An account with this email already exists.", Assert.Single(problem!.Errors["email"]));
        Assert.False(problem.Errors.ContainsKey("password"));
        Assert.DoesNotContain(existing.Email, string.Join(' ', problem.Errors.Values.SelectMany(messages => messages)));
    }

    [Fact]
    public async Task A_weak_password_is_rejected_and_leaves_no_company_behind()
    {
        using var client = factory.CreateAnonymousClient();
        var company = $"Orphan Co {Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration(company, NewEmail(), "short"), ApiJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await CompanyExistsAsync(company));
    }

    [Theory]
    [InlineData("short1a", "10 characters")]
    [InlineData("alllowercaseletters", "digit")]
    [InlineData("ALLUPPERCASE12345", "lowercase")]
    public async Task A_weak_password_says_which_rule_it_breaks(string password, string rule)
    {
        using var client = factory.CreateAnonymousClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration($"Rules Co {Guid.NewGuid():N}", NewEmail(), password), ApiJson.Options);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(problem!.Errors["password"], message => message.Contains(rule, StringComparison.Ordinal));
        Assert.False(problem.Errors.ContainsKey("email"));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("owner@localhost")]
    [InlineData("owner @example.test")]
    public async Task A_malformed_email_is_refused_next_to_the_email_box_and_leaves_no_company_behind(string email)
    {
        using var client = factory.CreateAnonymousClient();
        var company = $"Orphan Co {Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration(company, email, _password), ApiJson.Options);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Enter a valid email address.", Assert.Single(problem!.Errors["email"]));
        Assert.False(await CompanyExistsAsync(company));
    }

    [Fact]
    public async Task An_email_too_long_to_be_real_is_a_400_not_a_500()
    {
        using var client = factory.CreateAnonymousClient();
        var email = new string('a', 300) + "@example.test";

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration($"Long Co {Guid.NewGuid():N}", email, _password), ApiJson.Options);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("o'brien")]
    [InlineData("owner+invoices")]
    public async Task A_real_address_with_unusual_characters_can_register_and_sign_in(string name)
    {
        using var client = factory.CreateAnonymousClient();
        var email = $"{name}-{Guid.NewGuid():N}@example.test";

        var registered = await client.PostAsJsonAsync(
            "/api/v1/auth/register", Registration($"Unusual Co {Guid.NewGuid():N}", email, _password), ApiJson.Options);
        var signedIn = await client.PostAsJsonAsync(
            "/api/v1/auth/login", new LoginRequest(email, _password), ApiJson.Options);

        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        Assert.Equal(HttpStatusCode.OK, signedIn.StatusCode);
    }

    private static string NewEmail() => $"owner-{Guid.NewGuid():N}@example.test";

    private static RegisterRequest Registration(string company, string email, string password) =>
        new(new RegisterTenantRequest(company, VatStatus.NotRegistered, null, null, null), email, password);

    private async Task<bool> CompanyExistsAsync(string companyName)
    {
        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ClearedDbContext>();

        return await dbContext.Tenants.AnyAsync(t => t.CompanyName == companyName);
    }
}
