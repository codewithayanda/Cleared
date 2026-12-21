using Cleared.Domain.Payments;

namespace Cleared.Application.Abstractions;

public interface IPaymentRepository
{
    Task AddAsync(Payment payment, CancellationToken cancellationToken);

    Task<IReadOnlyList<Payment>> ListByInvoiceIdAsync(Guid tenantId, Guid invoiceId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Payment>> ListByTenantIdAsync(Guid tenantId, CancellationToken cancellationToken);

    // Every payment recorded against any of this customer's invoices, newest ReceivedAt first.
    // Backs the customer-details screen's "paid in last 12 months" and "usually pays in" figures.
    Task<IReadOnlyList<Payment>> ListByCustomerIdAsync(Guid tenantId, Guid customerId, CancellationToken cancellationToken);
}
