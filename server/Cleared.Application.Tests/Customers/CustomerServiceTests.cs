using Cleared.Application.Customers;
using Cleared.Application.Tests.TestDoubles;
using Cleared.Domain.Common;
using Cleared.Domain.Invoicing;
using Cleared.Domain.Payments;
using Cleared.Domain.Tenancy;

namespace Cleared.Application.Tests.Customers;

public class CustomerServiceTests
{
    private static readonly DateTimeOffset _now = new(2026, 8, 28, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly _today = new(2026, 8, 28);
    private static readonly Guid _tenantId = Guid.NewGuid();

    private readonly FakeCustomerRepository _repository = new();
    private readonly FakeInvoiceRepository _invoiceRepository = new();
    private readonly FakePaymentRepository _paymentRepository;

    public CustomerServiceTests()
    {
        _paymentRepository = new FakePaymentRepository(_invoiceRepository);
    }

    private CustomerService CreateService() => new(
        _invoiceRepository, _repository, _paymentRepository, new FakeClock(_today), new FakeUnitOfWork());

    private Customer Seed(Guid? tenantId = null)
    {
        var customer = Customer.Create(
            Guid.NewGuid(), tenantId ?? _tenantId, "Beta Co", _now,
            vatNumber: "4987654321", email: "ap@beta.test", address: "1 Main Road, Cape Town");
        _repository.Seed(customer);

        return customer;
    }

    private async Task<Customer> StoredAsync(Customer customer) =>
        (await _repository.GetByIdAsync(customer.TenantId, customer.Id, CancellationToken.None))!;

    [Fact]
    public async Task GetAsync_ACustomerOfTheTenant_ReturnsIt()
    {
        var customer = Seed();

        var response = await CreateService().GetAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.Equal(new CustomerResponse(
            customer.Id, _tenantId, "Beta Co", "4987654321", "ap@beta.test", "1 Main Road, Cape Town", null, false), response);
    }

    [Fact]
    public async Task GetAsync_AnotherTenantsCustomer_ReturnsNull()
    {
        var customer = Seed(tenantId: Guid.NewGuid());

        var response = await CreateService().GetAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.Null(response);
    }

    [Fact]
    public async Task UpdateAsync_ChangesEveryDetailAndGivesTheNewOnesBack()
    {
        var customer = Seed();
        var request = new UpdateCustomerRequest("Gamma Ltd", "4111111111", "accounts@gamma.test", "9 High Street");

        var response = await CreateService().UpdateAsync(_tenantId, customer.Id, request, CancellationToken.None);

        Assert.Equal(new CustomerResponse(
            customer.Id, _tenantId, "Gamma Ltd", "4111111111", "accounts@gamma.test", "9 High Street", null, false), response);
        var stored = await StoredAsync(customer);
        Assert.Equal("Gamma Ltd", stored.Name);
        Assert.Equal("9 High Street", stored.Address);
    }

    [Fact]
    public async Task UpdateAsync_CanClearTheOptionalDetails()
    {
        var customer = Seed();

        await CreateService().UpdateAsync(
            _tenantId, customer.Id, new UpdateCustomerRequest("Beta Co", null, null, null), CancellationToken.None);

        var stored = await StoredAsync(customer);
        Assert.Null(stored.VatNumber);
        Assert.Null(stored.Email);
        Assert.Null(stored.Address);
    }

    [Fact]
    public async Task UpdateAsync_AnotherTenantsCustomer_ReturnsNullAndChangesNothing()
    {
        var customer = Seed(tenantId: Guid.NewGuid());

        var response = await CreateService().UpdateAsync(
            _tenantId, customer.Id, new UpdateCustomerRequest("Hijacked", null, null, null), CancellationToken.None);

        Assert.Null(response);
        Assert.Equal("Beta Co", (await StoredAsync(customer)).Name);
    }

    [Fact]
    public async Task UpdateAsync_ABlankName_ThrowsAndChangesNothing()
    {
        var customer = Seed();

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService().UpdateAsync(
            _tenantId, customer.Id, new UpdateCustomerRequest(" ", null, null, null), CancellationToken.None));

        Assert.Equal("Beta Co", (await StoredAsync(customer)).Name);
    }

    [Fact]
    public async Task UpdateAsync_AnEmailThatCannotBeReal_ThrowsAndChangesNothing()
    {
        var customer = Seed();

        await Assert.ThrowsAsync<ArgumentException>(() => CreateService().UpdateAsync(
            _tenantId, customer.Id, new UpdateCustomerRequest("Beta Co", null, "not-an-email", null), CancellationToken.None));

        Assert.Equal("ap@beta.test", (await StoredAsync(customer)).Email);
    }

    [Fact]
    public async Task ArchiveAsync_ACustomerOfTheTenant_SetsIsArchived()
    {
        var customer = Seed();

        var response = await CreateService().ArchiveAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.True((await StoredAsync(customer)).IsArchived);
    }

    [Fact]
    public async Task ArchiveAsync_AnotherTenantsCustomer_ReturnsNullAndChangesNothing()
    {
        var customer = Seed(tenantId: Guid.NewGuid());

        var response = await CreateService().ArchiveAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.Null(response);
        Assert.False((await StoredAsync(customer)).IsArchived);
    }

    [Fact]
    public async Task ArchiveAsync_AlreadyArchived_Throws()
    {
        var customer = Seed();
        await CreateService().ArchiveAsync(_tenantId, customer.Id, CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().ArchiveAsync(
            _tenantId, customer.Id, CancellationToken.None));
    }

    [Fact]
    public async Task RestoreAsync_AnArchivedCustomerOfTheTenant_ClearsIsArchived()
    {
        var customer = Seed();
        await CreateService().ArchiveAsync(_tenantId, customer.Id, CancellationToken.None);

        var response = await CreateService().RestoreAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.False((await StoredAsync(customer)).IsArchived);
    }

    [Fact]
    public async Task RestoreAsync_AnotherTenantsCustomer_ReturnsNullAndChangesNothing()
    {
        var customer = Seed(tenantId: Guid.NewGuid());
        customer.Archive();

        var response = await CreateService().RestoreAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.Null(response);
        Assert.True((await StoredAsync(customer)).IsArchived);
    }

    [Fact]
    public async Task RestoreAsync_NotArchived_Throws()
    {
        var customer = Seed();

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService().RestoreAsync(
            _tenantId, customer.Id, CancellationToken.None));
    }

    private static readonly CustomerDetails _customerDetails = new("Beta Co", "1 Main Road, Cape Town", "4987654321");
    private static readonly SupplierDetails _supplierDetails = new("Acme Ltd", null, "1 Acme Way", "4123456789");
    private const decimal _standardRate = 0.15m;

    private Invoice SeedIssuedInvoice(
        Guid customerId, DateOnly issueDate, DateOnly dueDate, decimal unitPrice, DateTimeOffset? createdAt = null)
    {
        var invoice = Invoice.CreateDraft(Guid.NewGuid(), _tenantId, customerId, createdAt ?? _now);
        invoice.AddLine(Guid.NewGuid(), "Item", 1m, Money.Zar(unitPrice), VatTreatment.NotApplicable);
        invoice.Issue(
            $"INV-{invoice.Id:N}", issueDate, issueDate, dueDate, DocumentType.TaxInvoice, _standardRate,
            _customerDetails, _supplierDetails);
        _invoiceRepository.Seed(invoice);
        return invoice;
    }

    private Payment SeedPayment(Invoice invoice, decimal amount, DateOnly receivedAt)
    {
        var payment = Payment.RecordManual(Guid.NewGuid(), _tenantId, invoice.Id, Money.Zar(amount), receivedAt, _now);
        _paymentRepository.Seed(payment);
        invoice.RecordPaymentTotal(Money.Zar(amount));
        return payment;
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_UnknownCustomer_ReturnsNull()
    {
        var response = await CreateService().GetCustomerDetailsByIdAsync(
            _tenantId, Guid.NewGuid(), CancellationToken.None);

        Assert.Null(response);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_AnotherTenantsCustomer_ReturnsNull()
    {
        var customer = Seed(tenantId: Guid.NewGuid());

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.Null(response);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_NoInvoices_ReturnsZeroedTotalsAndNoRows()
    {
        var customer = Seed();

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal(customer.Id, response.Id);
        Assert.Equal("Beta Co", response.Name);
        Assert.False(response.IsArchived);
        Assert.Null(response.PaymentTermsDays);
        Assert.Equal("0.00", response.AmountOwed);
        Assert.Equal("0.00", response.OverdueAmount);
        Assert.Equal("0.00", response.PaidInLastTwelveMonths);
        Assert.Null(response.UsualPaysInDays);
        Assert.Empty(response.Invoices);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_UnpaidAndOverdueInvoices_SumsOwedAndOverdueSeparately()
    {
        var customer = Seed();
        // Due in the future relative to _today (2026-08-28): counted as owed, not overdue.
        SeedIssuedInvoice(customer.Id, new DateOnly(2026, 8, 1), new DateOnly(2026, 9, 10), 1000m);
        // Due in the past relative to _today: counted as both owed and overdue.
        SeedIssuedInvoice(customer.Id, new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 1), 500m);

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal("1500.00", response.AmountOwed);
        Assert.Equal("500.00", response.OverdueAmount);
        Assert.Equal(2, response.Invoices.Count);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_PartialPayment_ReducesOwedByAmountPaidOnly()
    {
        var customer = Seed();
        var invoice = SeedIssuedInvoice(customer.Id, new DateOnly(2026, 8, 1), new DateOnly(2026, 9, 10), 1000m);
        SeedPayment(invoice, 400m, new DateOnly(2026, 8, 15));

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal("600.00", response.AmountOwed);
        var row = Assert.Single(response.Invoices);
        Assert.Equal("400.00", row.AmountPaid);
        Assert.Equal("600.00", row.BalanceDue);
        Assert.False(row.IsOverdue);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_PaymentsOutsideTwelveMonthWindow_AreExcludedFromPaidInLastTwelveMonths()
    {
        var customer = Seed();
        var invoiceA = SeedIssuedInvoice(customer.Id, new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 31), 1000m);
        var invoiceB = SeedIssuedInvoice(customer.Id, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), 500m);
        SeedPayment(invoiceA, 1000m, new DateOnly(2024, 1, 20)); // more than 12 months before _today
        SeedPayment(invoiceB, 500m, new DateOnly(2026, 6, 15)); // within the last 12 months

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal("500.00", response.PaidInLastTwelveMonths);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_FullyPaidInvoices_ComputesUsualPaysInDaysAverage()
    {
        var customer = Seed();
        var invoiceA = SeedIssuedInvoice(customer.Id, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), 1000m);
        SeedPayment(invoiceA, 1000m, new DateOnly(2026, 6, 11)); // 10 days after issue
        var invoiceB = SeedIssuedInvoice(customer.Id, new DateOnly(2026, 7, 1), new DateOnly(2026, 7, 30), 500m);
        SeedPayment(invoiceB, 500m, new DateOnly(2026, 7, 21)); // 20 days after issue

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal(15, response.UsualPaysInDays);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_InvoiceRows_DoNotRepeatTenantOrCustomerId()
    {
        var customer = Seed();
        var invoice = SeedIssuedInvoice(customer.Id, new DateOnly(2026, 8, 1), new DateOnly(2026, 9, 10), 1000m);

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        var row = Assert.Single(response.Invoices);
        Assert.Equal(invoice.Id, row.Id);
        Assert.Equal("Issued", row.Status);
    }

    [Fact]
    public async Task GetCustomerDetailsByIdAsync_InvoicesAreOrderedNewestFirst()
    {
        var customer = Seed();
        var older = SeedIssuedInvoice(
            customer.Id, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 30), 100m, createdAt: _now.AddDays(-10));
        var newer = SeedIssuedInvoice(
            customer.Id, new DateOnly(2026, 8, 1), new DateOnly(2026, 8, 30), 200m, createdAt: _now);

        var response = await CreateService().GetCustomerDetailsByIdAsync(_tenantId, customer.Id, CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal([newer.Id, older.Id], response.Invoices.Select(i => i.Id));
    }
}
