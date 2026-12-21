using Cleared.Application.Payments;
using Cleared.Application.Tests.TestDoubles;
using Cleared.Domain.Common;
using Cleared.Domain.Invoicing;
using Cleared.Domain.Payments;

namespace Cleared.Application.Tests.Payments;

public class PaymentServiceTests
{
    private static readonly Guid _tenantId = Guid.NewGuid();
    private static readonly Guid _customerId = Guid.NewGuid();
    private static readonly Guid _userId = Guid.NewGuid();
    private static readonly DateTimeOffset _createdAt = new(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly CustomerDetails _customerDetails = new("Beta Co", "1 Main Road", null);
    private static readonly SupplierDetails _supplierDetails = new("Acme Ltd", null, "1 Acme Way", "4123456789");
    private static readonly DateOnly _issueDate = new(2026, 9, 1);
    private static readonly DateOnly _receivedAt = new(2026, 9, 10);
    private const decimal StandardRate = 0.15m;

    private readonly FakeInvoiceRepository _invoiceRepository = new();
    private readonly FakePaymentRepository _paymentRepository;
    private readonly FakeAuditLogRepository _auditLogRepository = new();

    public PaymentServiceTests()
    {
        _paymentRepository = new FakePaymentRepository(_invoiceRepository);
    }

    private PaymentService CreateService() => new(
        _invoiceRepository, new FakeInvoiceLock(_invoiceRepository), _paymentRepository,
        _auditLogRepository, new FakeUnitOfWork(),
        new FakeCurrentUserContext(_userId), new FakeClock(_receivedAt));

    private Invoice SeedIssuedInvoice(decimal unitPrice = 1000m)
    {
        var invoice = Invoice.CreateDraft(Guid.NewGuid(), _tenantId, _customerId, _createdAt);
        invoice.AddLine(Guid.NewGuid(), "Item", 1m, Money.Zar(unitPrice), VatTreatment.Standard);
        invoice.Issue(
            "INV-2026-0001", _issueDate, _issueDate, _issueDate.AddDays(30), DocumentType.TaxInvoice, StandardRate,
            _customerDetails, _supplierDetails);
        _invoiceRepository.Seed(invoice);
        return invoice;
    }

    [Fact]
    public async Task RecordAsync_UnknownInvoice_ReturnsNull()
    {
        var service = CreateService();

        var result = await service.RecordAsync(
            _tenantId, Guid.NewGuid(), new RecordPaymentRequest("100.00", _receivedAt, null), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task RecordAsync_DraftInvoice_Throws()
    {
        var invoice = Invoice.CreateDraft(Guid.NewGuid(), _tenantId, _customerId, _createdAt);
        invoice.AddLine(Guid.NewGuid(), "Item", 1m, Money.Zar(100m), VatTreatment.Standard);
        _invoiceRepository.Seed(invoice);
        var service = CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("100.00", _receivedAt, null), CancellationToken.None));
    }

    [Fact]
    public async Task RecordAsync_PartialAmount_LeavesInvoicePartiallyPaidAndReturnsPaymentDetails()
    {
        var invoice = SeedIssuedInvoice(); // Total = 1150.00
        var service = CreateService();

        var payment = await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("500.00", _receivedAt, "EFT ref 123"), CancellationToken.None);

        Assert.NotNull(payment);
        Assert.Equal("500.00", payment.Amount);
        Assert.Equal("Manual", payment.Method);
        Assert.Equal("EFT ref 123", payment.Reference);
        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
    }

    [Fact]
    public async Task RecordAsync_FullAmount_MarksInvoicePaid()
    {
        var invoice = SeedIssuedInvoice(); // Total = 1150.00
        var service = CreateService();

        await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("1150.00", _receivedAt, null), CancellationToken.None);

        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public async Task RecordAsync_SecondPaymentCompletingTheTotal_MarksInvoicePaid()
    {
        var invoice = SeedIssuedInvoice(); // Total = 1150.00
        var service = CreateService();

        await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("500.00", _receivedAt, null), CancellationToken.None);
        await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("650.00", _receivedAt, null), CancellationToken.None);

        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public async Task RecordAsync_AmountExceedingWhatsOwed_Throws()
    {
        var invoice = SeedIssuedInvoice(); // Total = 1150.00
        var service = CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("1150.01", _receivedAt, null), CancellationToken.None));
    }

    [Fact]
    public async Task RecordAsync_ValidPayment_WritesAnAuditLogEntry()
    {
        var invoice = SeedIssuedInvoice();
        var service = CreateService();

        await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("500.00", _receivedAt, null), CancellationToken.None);

        var entry = Assert.Single(_auditLogRepository.Entries);
        Assert.Equal(_userId, entry.UserId);
        Assert.Equal("PaymentRecorded", entry.Action);
        Assert.Equal(invoice.Id, entry.EntityId);
    }

    [Fact]
    public async Task RecordAsync_ValidPayment_StampsRecordedAtFromTheClock()
    {
        var invoice = SeedIssuedInvoice();
        var service = CreateService();

        var payment = await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("500.00", _receivedAt, null), CancellationToken.None);

        // The clock's UtcNow, not ReceivedAt, which is a date the Owner typed in.
        Assert.Equal(_receivedAt.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), payment!.RecordedAt);
    }

    [Fact]
    public async Task ListAsync_UnknownInvoice_ReturnsNull()
    {
        var service = CreateService();

        var result = await service.ListAsync(_tenantId, Guid.NewGuid(), CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task ListAsync_MultiplePayments_ReturnsThemMostRecentFirst()
    {
        var invoice = SeedIssuedInvoice();
        var service = CreateService();
        // Seeded with distinct RecordedAt values because CreateService()'s FakeClock returns
        // a fixed instant, so recording both through RecordAsync would tie the timestamps.
        var earlier = new DateTimeOffset(2026, 9, 10, 9, 0, 0, TimeSpan.Zero);
        var later = new DateTimeOffset(2026, 9, 11, 9, 0, 0, TimeSpan.Zero);
        _paymentRepository.Seed(
            Payment.RecordManual(Guid.NewGuid(), _tenantId, invoice.Id, Money.Zar(500m), _receivedAt, earlier, "first"));
        _paymentRepository.Seed(
            Payment.RecordManual(Guid.NewGuid(), _tenantId, invoice.Id, Money.Zar(650m), _receivedAt, later, "second"));

        var payments = await service.ListAsync(_tenantId, invoice.Id, CancellationToken.None);

        Assert.Equal(["second", "first"], payments!.Select(p => p.Reference));
    }

    [Fact]
    public async Task ListAsync_AnotherTenantsInvoice_ReturnsNull()
    {
        var invoice = SeedIssuedInvoice();
        var service = CreateService();
        await service.RecordAsync(
            _tenantId, invoice.Id, new RecordPaymentRequest("500.00", _receivedAt, null), CancellationToken.None);

        var result = await service.ListAsync(Guid.NewGuid(), invoice.Id, CancellationToken.None);

        Assert.Null(result);
    }
}
