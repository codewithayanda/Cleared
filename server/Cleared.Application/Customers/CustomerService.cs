using Cleared.Application.Abstractions;
using Cleared.Application.Invoices;
using Cleared.Domain.Common;
using Cleared.Domain.Invoicing;
using Cleared.Domain.Tenancy;


namespace Cleared.Application.Customers;

public sealed class CustomerService(
    IInvoiceRepository invoiceRepository,
    ICustomerRepository customerRepository,
    IPaymentRepository paymentRepository,
    IClock clock,
    IUnitOfWork unitOfWork)
{

    public async Task<CustomerResponse> CreateAsync(
        Guid tenantId, CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = Customer.Create(
            Guid.NewGuid(), tenantId, request.Name, DateTimeOffset.UtcNow,
            request.VatNumber, request.Email, request.Address, request.PaymentTermsDays);

        await customerRepository.AddAsync(customer, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CustomerMapper.ToResponse(customer);
    }

    public async Task<IReadOnlyList<CustomerResponse>> ListAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        var customers = await customerRepository.ListAsync(tenantId, cancellationToken);

        return customers.Select(CustomerMapper.ToResponse).ToList();
    }

    public async Task<CustomerResponse?> GetAsync(
        Guid tenantId, Guid customerId, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(tenantId, customerId, cancellationToken);

        return customer is null ? null : CustomerMapper.ToResponse(customer);
    }

    // Invoices that were issued already are not touched: each holds its own copy of the details.
    public async Task<CustomerResponse?> UpdateAsync(
        Guid tenantId, Guid customerId, UpdateCustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(tenantId, customerId, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        customer.UpdateDetails(
            request.Name, request.VatNumber, request.Email, request.Address, request.PaymentTermsDays);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CustomerMapper.ToResponse(customer);
    }

    public async Task<CustomerResponse?> ArchiveAsync(
        Guid tenantId, Guid customerId, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(tenantId, customerId, cancellationToken);
        if (customer is null)
        {
            return null;
        }
        customer.Archive();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerMapper.ToResponse(customer);
    }

    public async Task<CustomerResponse?> RestoreAsync(
        Guid tenantId, Guid customerId, CancellationToken cancellationToken)
    {
        var customer = await customerRepository.GetByIdAsync(tenantId, customerId, cancellationToken);
        if (customer is null)
        {
            return null;
        }
        customer.Restore();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerMapper.ToResponse(customer);
    }

    public async Task<CustomerDetailsResponse?> GetCustomerDetailsByIdAsync(
        Guid tenantId, Guid customerId, CancellationToken cancellationToken)
    {
        if (customerId == Guid.Empty || tenantId == Guid.Empty)
        {
            return null;
        }

        var customer = await customerRepository.GetByIdAsync(tenantId, customerId, cancellationToken);
        if (customer is null)
        {
            return null;
        }

        var invoices = await invoiceRepository.GetAllCustomerInvoicesByIdAsync(tenantId, customerId, cancellationToken);
        var payments = await paymentRepository.ListByCustomerIdAsync(tenantId, customerId, cancellationToken);
        var paymentsByInvoiceId = payments
            .GroupBy(p => p.InvoiceId)
            .ToDictionary(g => g.Key, g => g.Aggregate(Money.Zero, (total, p) => total.Add(p.Amount)));

        var today = clock.Today;

        var amountOwed = Money.Zero;
        var overdueAmount = Money.Zero;
        var invoiceRows = new List<CustomerInvoiceRowResponse>(invoices.Count);

        foreach (var invoice in invoices)
        {
            var amountPaid = paymentsByInvoiceId.GetValueOrDefault(invoice.Id, Money.Zero);
            var balanceDue = invoice.Total.Subtract(amountPaid);
            var isOverdue = invoice.IsOverdue(today);

            if (invoice.Status is InvoiceStatus.Issued or InvoiceStatus.PartiallyPaid)
            {
                amountOwed = amountOwed.Add(balanceDue);
                if (isOverdue)
                {
                    overdueAmount = overdueAmount.Add(balanceDue);
                }
            }

            invoiceRows.Add(new CustomerInvoiceRowResponse(
                invoice.Id,
                invoice.Status.ToString(),
                invoice.DocumentType?.ToString(),
                invoice.Number,
                invoice.IssueDate,
                invoice.DueDate,
                FormatMoney(invoice.Total),
                FormatMoney(amountPaid),
                FormatMoney(balanceDue),
                isOverdue));
        }

        var twelveMonthsAgo = today.AddMonths(-12);
        var paidInLastTwelveMonths = payments
            .Where(p => p.ReceivedAt >= twelveMonthsAgo)
            .Aggregate(Money.Zero, (total, p) => total.Add(p.Amount));

        var usualPaysInDays = CalculateUsualPaysInDays(invoices, payments);

        return new CustomerDetailsResponse(
            customer.Id,
            customer.TenantId,
            customer.Name,
            customer.VatNumber,
            customer.Email,
            customer.Address,
            customer.IsArchived,
            customer.PaymentTermsDays,
            FormatMoney(amountOwed),
            FormatMoney(overdueAmount),
            FormatMoney(paidInLastTwelveMonths),
            usualPaysInDays,
            invoiceRows);
    }

    // Average, across fully-paid invoices, of the days between IssueDate and the date the last
    // payment arrived that brought the invoice to Paid. Null when there is nothing to average yet.
    private static double? CalculateUsualPaysInDays(
        IReadOnlyList<Invoice> invoices, IReadOnlyList<Domain.Payments.Payment> payments)
    {
        var paymentsByInvoiceId = payments.ToLookup(p => p.InvoiceId);
        var daysToPay = new List<double>();

        foreach (var invoice in invoices.Where(i => i.Status == InvoiceStatus.Paid && i.IssueDate is not null))
        {
            var lastPaymentDate = paymentsByInvoiceId[invoice.Id]
                .Select(p => p.ReceivedAt)
                .DefaultIfEmpty()
                .Max();

            if (lastPaymentDate == default)
            {
                continue;
            }

            daysToPay.Add((lastPaymentDate.ToDateTime(TimeOnly.MinValue) - invoice.IssueDate!.Value.ToDateTime(TimeOnly.MinValue)).TotalDays);
        }

        return daysToPay.Count == 0 ? null : daysToPay.Average();
    }

    private static string FormatMoney(Money money) =>
        money.Amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
}
