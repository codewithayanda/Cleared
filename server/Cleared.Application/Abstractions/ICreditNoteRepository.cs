using Cleared.Domain.Invoicing;

namespace Cleared.Application.Abstractions;

public interface ICreditNoteRepository
{
    Task AddAsync(CreditNote creditNote, CancellationToken cancellationToken);

    Task<IReadOnlyList<CreditNote>> ListByInvoiceIdAsync(
        Guid tenantId, Guid invoiceId, CancellationToken cancellationToken);

    Task<IReadOnlyList<CreditNote>> ListIssuedBetweenAsync(
        Guid tenantId, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
