using System.Net.Http.Json;
using Cleared.Application.CreditNotes;
using Cleared.Application.Invoices;
using Cleared.Application.Vat;
using Cleared.Domain.Tenancy;

namespace Cleared.Integration.Tests;

[Collection(ApiCollection.Name)]
public class VatPeriodTests(ClearedApiFactory factory)
{
    private const string _url = "api/v1/vat/periods/current";

    // The API's own calendar day, which is South African time, so the invoice lands in its current period.
    private static readonly DateOnly _today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(2));

    private static async Task<CurrentVatPeriodResponse> CurrentPeriodAsync(TestTenant tenant) =>
        (await tenant.Client.GetFromJsonAsync<CurrentVatPeriodResponse>(_url, ApiJson.Options))!;

    private static async Task<InvoiceResponse> IssueInvoiceAsync(TestTenant tenant)
    {
        var customer = await tenant.Client.CreateCustomerAsync("Karoo Coffee Roasters");

        return await tenant.Client.CreateIssuedInvoiceAsync(
            customer.Id, new IssueInvoiceRequest(_today, _today.AddDays(30)));
    }

    [Fact]
    public async Task Each_tenant_sees_only_the_VAT_on_its_own_invoices()
    {
        var owner = await factory.CreateTenantAsync(vatCategory: VatCategory.B);
        var other = await factory.CreateTenantAsync(vatCategory: VatCategory.B);
        await IssueInvoiceAsync(owner);

        var ownerPeriod = (await CurrentPeriodAsync(owner)).Period!;
        var otherPeriod = (await CurrentPeriodAsync(other)).Period!;

        // Two lines' worth of R500 at 15%.
        Assert.Equal("150.00", ownerPeriod.OutputTax);
        Assert.Equal(1, ownerPeriod.InvoiceCount);
        Assert.Equal("0.00", otherPeriod.OutputTax);
        Assert.Equal(0, otherPeriod.InvoiceCount);
        Assert.Equal(VatPeriod.Containing(_today, VatCategory.B).Start, ownerPeriod.Start);
    }

    [Fact]
    public async Task A_credit_note_takes_its_VAT_back_off()
    {
        var owner = await factory.CreateTenantAsync(vatCategory: VatCategory.A);
        var invoice = await IssueInvoiceAsync(owner);
        await owner.Client.PostJsonAsync<CreditNoteResponse>(
            $"api/v1/invoices/{invoice.Id}/credit-notes",
            new CreateCreditNoteRequest("Cancelled order", [new CreateCreditNoteLineRequest(invoice.Lines[0].Id, 2)]));

        var period = (await CurrentPeriodAsync(owner)).Period!;

        Assert.Equal("0.00", period.OutputTax);
        Assert.Equal(1, period.InvoiceCount);
        Assert.Equal(1, period.CreditNoteCount);
    }

    [Fact]
    public async Task A_company_not_registered_for_VAT_is_told_so()
    {
        var tenant = await factory.CreateTenantAsync();

        var result = await CurrentPeriodAsync(tenant);

        Assert.Equal(CurrentVatPeriodStatus.NotRegistered, result.Status);
        Assert.Null(result.Period);
    }
}
