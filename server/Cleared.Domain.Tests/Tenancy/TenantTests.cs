using Cleared.Domain.Tenancy;

namespace Cleared.Domain.Tests.Tenancy;

public class TenantTests
{
    private static readonly DateTimeOffset _now = new(2026, 8, 28, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Register_Registered_RequiresVatNumber()
    {
        Assert.Throws<ArgumentException>(() =>
            Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.Registered, null, null, _now));
    }

    [Fact]
    public void Register_NotRegistered_RejectsVatNumber()
    {
        Assert.Throws<ArgumentException>(() =>
            Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, "4123456789", null, _now));
    }

    [Fact]
    public void Register_NotRegistered_RejectsVatCategory()
    {
        Assert.Throws<ArgumentException>(() =>
            Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, VatCategory.B, _now));
    }

    [Fact]
    public void Register_RegisteredWithCategory_SetsIt()
    {
        var tenant = Tenant.Register(
            Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.Registered, "4123456789", VatCategory.B, _now);

        Assert.Equal(VatCategory.B, tenant.VatCategory);
    }

    [Fact]
    public void Register_BlankCompanyName_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            Tenant.Register(Guid.NewGuid(), "  ", VatStatus.NotRegistered, null, null, _now));
    }

    [Fact]
    public void Register_NotRegisteredTenant_CannotIssueTaxInvoices()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        Assert.False(tenant.CanIssueTaxInvoices());
    }

    [Fact]
    public void Register_RegisteredTenant_CanIssueTaxInvoices()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.Registered, "4123456789", null, _now);

        Assert.True(tenant.CanIssueTaxInvoices());
    }

    [Fact]
    public void RegisterForVat_NotRegisteredTenant_BecomesRegistered()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        tenant.RegisterForVat("4123456789");

        Assert.Equal(VatStatus.Registered, tenant.VatStatus);
        Assert.Equal("4123456789", tenant.VatNumber);
        Assert.True(tenant.CanIssueTaxInvoices());
    }

    [Fact]
    public void RegisterForVat_AlreadyRegistered_Throws()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.Registered, "4123456789", null, _now);

        Assert.Throws<InvalidOperationException>(() => tenant.RegisterForVat("4999999999"));
    }

    [Fact]
    public void RegisterForVat_BlankVatNumber_Throws()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        Assert.Throws<ArgumentException>(() => tenant.RegisterForVat(""));
    }

    [Fact]
    public void Rename_UpdatesCompanyAndTradingName()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        tenant.Rename("Acme Holdings (Pty) Ltd", "Acme");

        Assert.Equal("Acme Holdings (Pty) Ltd", tenant.CompanyName);
        Assert.Equal("Acme", tenant.TradingName);
    }

    [Fact]
    public void Register_NoProfileDetails_LeavesThemNull()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        Assert.Null(tenant.Address);
        Assert.Null(tenant.BankName);
        Assert.Null(tenant.BankAccountNumber);
        Assert.Null(tenant.BankBranchCode);
    }

    [Fact]
    public void Register_WithProfileDetails_SetsThem()
    {
        var tenant = Tenant.Register(
            Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now,
            address: "1 Main Road, Cape Town", bankName: "Standard Bank",
            bankAccountNumber: "123456789", bankBranchCode: "051001");

        Assert.Equal("1 Main Road, Cape Town", tenant.Address);
        Assert.Equal("Standard Bank", tenant.BankName);
        Assert.Equal("123456789", tenant.BankAccountNumber);
        Assert.Equal("051001", tenant.BankBranchCode);
    }

    [Fact]
    public void UpdateProfile_SetsAddressAndBankingDetails()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        tenant.UpdateProfile("1 Main Road, Cape Town", "FNB", "987654321", "250655");

        Assert.Equal("1 Main Road, Cape Town", tenant.Address);
        Assert.Equal("FNB", tenant.BankName);
        Assert.Equal("987654321", tenant.BankAccountNumber);
        Assert.Equal("250655", tenant.BankBranchCode);
    }

    [Fact]
    public void UpdateProfile_WithNulls_ClearsExistingDetails()
    {
        var tenant = Tenant.Register(
            Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now,
            address: "1 Main Road", bankName: "FNB", bankAccountNumber: "123", bankBranchCode: "250655");

        tenant.UpdateProfile(null, null, null, null);

        Assert.Null(tenant.Address);
        Assert.Null(tenant.BankName);
        Assert.Null(tenant.BankAccountNumber);
        Assert.Null(tenant.BankBranchCode);
    }

    [Fact]
    public void ChangeVatCategory_RegisteredTenant_SetsAndClearsIt()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.Registered, "4123456789", null, _now);

        tenant.ChangeVatCategory(VatCategory.A);
        Assert.Equal(VatCategory.A, tenant.VatCategory);

        tenant.ChangeVatCategory(null);
        Assert.Null(tenant.VatCategory);
    }

    [Fact]
    public void ChangeVatCategory_NotRegisteredTenant_Throws()
    {
        var tenant = Tenant.Register(Guid.NewGuid(), "Acme (Pty) Ltd", VatStatus.NotRegistered, null, null, _now);

        Assert.Throws<InvalidOperationException>(() => tenant.ChangeVatCategory(VatCategory.B));
        Assert.Null(tenant.VatCategory);
    }
}
