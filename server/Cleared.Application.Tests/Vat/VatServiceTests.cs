using Cleared.Application.Tests.TestDoubles;
using Cleared.Application.Vat;
using Cleared.Domain.Common;
using Cleared.Domain.Invoicing;
using Cleared.Domain.Tenancy;

namespace Cleared.Application.Tests.Vat;

public class VatServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _today = new(2026, 12, 10);
    private static readonly CustomerDetails _customer = new("Table Bay Hospitality", "1 Dock Road", null);
    private static readonly SupplierDetails _supplier = new("Ubuntu Brand Studio", null, "Woodstock", "4730291846");
    private const decimal _standardRate = 0.15m;

    private readonly FakeTenantRepository _tenantRepository = new();
    private readonly FakeInvoiceRepository _invoiceRepository = new();
    private readonly FakeCreditNoteRepository _creditNoteRepository = new();

    private VatService CreateService() =>
        new(_tenantRepository, _invoiceRepository, _creditNoteRepository, new FakeClock(_today));

    private Guid SeedTenant(VatStatus vatStatus, VatCategory? category)
    {
        var vatNumber = vatStatus == VatStatus.Registered ? "4730291846" : null;
        var tenant = Tenant.Register(Guid.NewGuid(), "Ubuntu Brand Studio", vatStatus, vatNumber, category, _now);
        _tenantRepository.Seed(tenant);

        return tenant.Id;
    }

    // One standard-rated line, so the VAT is 15% of the price.
    private Invoice SeedInvoice(Guid tenantId, decimal price, DateOnly? issuedOn)
    {
        var invoice = Invoice.CreateDraft(Guid.NewGuid(), tenantId, Guid.NewGuid(), _now);
        invoice.AddLine(Guid.NewGuid(), "Brand workshop", 1m, Money.Zar(price), VatTreatment.Standard);

        if (issuedOn is { } date)
        {
            invoice.Issue(
                "INV-2026-0001", date, date, date.AddDays(30), DocumentType.TaxInvoice, _standardRate,
                _customer, _supplier);
        }

        _invoiceRepository.Seed(invoice);

        return invoice;
    }

    private async Task SeedCreditNoteAsync(Invoice invoice, DateOnly issuedOn)
    {
        var line = invoice.Lines[0];
        var creditNote = CreditNote.Create(
            Guid.NewGuid(), invoice.TenantId, invoice.Id, "CN-2026-0001", "Cancelled job", issuedOn, _standardRate,
            [new CreditNoteLineRequest(line.Id, line.Description, line.Quantity, line.UnitPrice, line.VatTreatment)]);
        await _creditNoteRepository.AddAsync(creditNote, CancellationToken.None);
    }

    [Fact]
    public async Task GetCurrentPeriodAsync_NotVatRegistered_SaysSoWithoutAPeriod()
    {
        var tenantId = SeedTenant(VatStatus.NotRegistered, null);

        var result = await CreateService().GetCurrentPeriodAsync(tenantId, CancellationToken.None);

        Assert.Equal(CurrentVatPeriodStatus.NotRegistered, result!.Status);
        Assert.Null(result.Period);
    }

    [Fact]
    public async Task GetCurrentPeriodAsync_RegisteredWithoutCategory_AsksForTheCategory()
    {
        var tenantId = SeedTenant(VatStatus.Registered, null);

        var result = await CreateService().GetCurrentPeriodAsync(tenantId, CancellationToken.None);

        Assert.Equal(CurrentVatPeriodStatus.CategoryNotSet, result!.Status);
        Assert.Null(result.Period);
    }

    [Fact]
    public async Task GetCurrentPeriodAsync_UnknownTenant_ReturnsNull()
    {
        Assert.Null(await CreateService().GetCurrentPeriodAsync(Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task GetCurrentPeriodAsync_CategoryB_GivesThePeriodTheDueDateAndTheDaysLeft()
    {
        var tenantId = SeedTenant(VatStatus.Registered, VatCategory.B);

        var period = (await CreateService().GetCurrentPeriodAsync(tenantId, CancellationToken.None))!.Period!;

        Assert.Equal("B", period.Category);
        Assert.Equal(new DateOnly(2026, 11, 1), period.Start);
        Assert.Equal(new DateOnly(2026, 12, 31), period.End);
        Assert.Equal(new DateOnly(2027, 1, 29), period.DueDate);
        Assert.Equal(50, period.DaysUntilDue);
        Assert.Equal("0.00", period.OutputTax);
    }

    [Fact]
    public async Task GetCurrentPeriodAsync_CountsOnlyThisTenantsInvoicesIssuedInThePeriod()
    {
        var tenantId = SeedTenant(VatStatus.Registered, VatCategory.B);
        SeedInvoice(tenantId, 1000m, new DateOnly(2026, 11, 1));
        SeedInvoice(tenantId, 2000m, new DateOnly(2026, 12, 9));
        SeedInvoice(tenantId, 4000m, new DateOnly(2026, 10, 31));
        SeedInvoice(tenantId, 8000m, issuedOn: null);
        SeedInvoice(SeedTenant(VatStatus.Registered, VatCategory.B), 16000m, new DateOnly(2026, 12, 1));

        var period = (await CreateService().GetCurrentPeriodAsync(tenantId, CancellationToken.None))!.Period!;

        Assert.Equal("450.00", period.OutputTax);
        Assert.Equal(2, period.InvoiceCount);
    }

    [Fact]
    public async Task GetCurrentPeriodAsync_TakesOffCreditNotesIssuedInThePeriod()
    {
        var tenantId = SeedTenant(VatStatus.Registered, VatCategory.B);
        var cancelledThisPeriod = SeedInvoice(tenantId, 1000m, new DateOnly(2026, 11, 3));
        await SeedCreditNoteAsync(cancelledThisPeriod, new DateOnly(2026, 11, 20));
        cancelledThisPeriod.Cancel();
        var creditedFromLastPeriod = SeedInvoice(tenantId, 2000m, new DateOnly(2026, 10, 15));
        await SeedCreditNoteAsync(creditedFromLastPeriod, new DateOnly(2026, 12, 2));

        var period = (await CreateService().GetCurrentPeriodAsync(tenantId, CancellationToken.None))!.Period!;

        // 150.00 charged and given back on the cancelled invoice, 300.00 given back on last period's.
        Assert.Equal("-300.00", period.OutputTax);
        Assert.Equal(1, period.InvoiceCount);
        Assert.Equal(2, period.CreditNoteCount);
    }
}
