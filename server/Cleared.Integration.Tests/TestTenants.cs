using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cleared.Application.Auth;
using Cleared.Application.Tenants;
using Cleared.Domain.Tenancy;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cleared.Integration.Tests;

public sealed record TestTenant(Guid TenantId, string Email, string Password, HttpClient Client);

public static class ApiJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}

public static class ClearedApiFactoryExtensions
{
    private const string _password = "Integration-Tests-1!";

    // Redirects stay off so an unexpected 3xx fails a test instead of being followed. Cookies stay
    // off too: a test passes the refresh cookie by hand, so it knows exactly what each request carried.
    public static HttpClient CreateAnonymousClient(this WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    // Registers through the real endpoint, so tests take the same path a user does. The email starts
    // confirmed so the rest of the suite is not held back by it. A test about confirming asks for an
    // account that has not been. Passing a VAT category registers the company for VAT, with the
    // address a tax invoice needs.
    public static async Task<TestTenant> CreateTenantAsync(
        this ClearedApiFactory factory, bool confirmEmail = true, VatCategory? vatCategory = null)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var email = $"owner-{suffix}@example.test";
        using var anonymous = factory.CreateAnonymousClient();
        var company = vatCategory is null
            ? new RegisterTenantRequest($"Test Co {suffix}", VatStatus.NotRegistered, null, null, null)
            : new RegisterTenantRequest(
                $"Test Co {suffix}", VatStatus.Registered, "4123456789", vatCategory, null, "1 Main Road, Cape Town");

        var response = await anonymous.PostAsJsonAsync(
            "/api/v1/auth/register", new RegisterRequest(company, email, _password), ApiJson.Options);
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<AuthResponse>(ApiJson.Options))!;

        if (confirmEmail)
        {
            await SessionTestSupport.ExecuteAsync(
                factory,
                "UPDATE \"AspNetUsers\" SET email_confirmed = true WHERE normalized_email = @email",
                ("email", email.ToUpperInvariant()));
        }

        var client = factory.CreateDefaultClient(new IdempotencyKeyHandler());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var tenant = (await client.GetFromJsonAsync<TenantResponse>("/api/v1/tenants/me", ApiJson.Options))!;

        return new TestTenant(tenant.Id, email, _password, client);
    }
}
