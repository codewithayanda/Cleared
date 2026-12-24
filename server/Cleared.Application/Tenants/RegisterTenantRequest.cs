using Cleared.Domain.Tenancy;

namespace Cleared.Application.Tenants;

public sealed record RegisterTenantRequest(
    string CompanyName,
    VatStatus VatStatus,
    string? VatNumber,
    VatCategory? VatCategory,
    string? TradingName,
    string? Address = null,
    string? BankName = null,
    string? BankAccountNumber = null,
    string? BankBranchCode = null);

// Address and the banking fields are set after sign-up via UpdateProfileAsync; they are
// not always known at registration. See the company-profile settings screen.
public sealed record UpdateTenantProfileRequest(
    string? Address, string? BankName, string? BankAccountNumber, string? BankBranchCode);

// Its own request, not a field on UpdateTenantProfileRequest, so saving the profile can never
// clear a category it did not send.
public sealed record UpdateVatCategoryRequest(VatCategory? VatCategory);

public sealed record TenantResponse(
    Guid Id,
    string CompanyName,
    string? TradingName,
    string VatStatus,
    string? VatNumber,
    string? VatCategory,
    string? Address,
    string? BankName,
    string? BankAccountNumber,
    string? BankBranchCode);
