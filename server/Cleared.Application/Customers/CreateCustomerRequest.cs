using Cleared.Application.Invoices;

namespace Cleared.Application.Customers;

public sealed record CreateCustomerRequest(string Name, string? VatNumber, string? Email, string? Address, int? PaymentTermsDays);

public sealed record CustomerResponse(Guid Id, Guid TenantId, string Name, string? VatNumber, string? Email, string? Address, int? PaymentTermsDays, bool IsArchived);

// One row of the customer's invoice table. TenantId/CustomerId are left off: every row already
// belongs to the customer this response is for. Lines are left off too: the table links to
// GET /invoices/{id} for that detail, Id is all it needs to build that link.
public sealed record CustomerInvoiceRowResponse(
    Guid Id,
    string Status,
    string? DocumentType,
    string? Number,
    DateOnly? IssueDate,
    DateOnly? DueDate,
    string Total,
    string AmountPaid,
    string BalanceDue,
    bool IsOverdue);

// AmountOwed is the balance still outstanding across every non-cancelled invoice; OverdueAmount is the
// subset of that past its due date. PaidInLastTwelveMonths and UsualPaysInDays are derived from payment
// history (see CustomerService.GetCustomerDetailsByIdAsync) and are null when there is no payment history
// yet to compute them from. PaymentTermsDays is null when no default has been set.
public sealed record CustomerDetailsResponse(
    Guid Id,
    Guid TenantId,
    string Name,
    string? VatNumber,
    string? Email,
    string? Address,
    bool IsArchived,
    int? PaymentTermsDays,
    string AmountOwed,
    string OverdueAmount,
    string PaidInLastTwelveMonths,
    double? UsualPaysInDays,
    IReadOnlyList<CustomerInvoiceRowResponse> Invoices);
