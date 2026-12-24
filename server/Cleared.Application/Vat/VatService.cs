using System.Globalization;
using Cleared.Application.Abstractions;
using Cleared.Domain.Common;
using Cleared.Domain.Tenancy;

namespace Cleared.Application.Vat;

public sealed class VatService(
    ITenantRepository tenantRepository,
    IInvoiceRepository invoiceRepository,
    ICreditNoteRepository creditNoteRepository,
    IClock clock)
{
    // Uses the invoice basis: VAT counts in the period the invoice was issued, whether or not it
    // has been paid. A cancelled invoice still counts, because the credit note that cancelled it
    // takes the VAT back off in the period the credit note was issued.
    public async Task<CurrentVatPeriodResponse?> GetCurrentPeriodAsync(
        Guid tenantId, CancellationToken cancellationToken)
    {
        var tenant = await tenantRepository.GetByIdAsync(tenantId, cancellationToken);
        if (tenant is null)
        {
            return null;
        }

        if (tenant.VatStatus != VatStatus.Registered)
        {
            return new CurrentVatPeriodResponse(CurrentVatPeriodStatus.NotRegistered, null);
        }

        if (tenant.VatCategory is not { } category)
        {
            return new CurrentVatPeriodResponse(CurrentVatPeriodStatus.CategoryNotSet, null);
        }

        var today = clock.Today;
        var period = VatPeriod.Containing(today, category);

        var invoices = await invoiceRepository.ListIssuedBetweenAsync(
            tenantId, period.Start, period.End, cancellationToken);
        var creditNotes = await creditNoteRepository.ListIssuedBetweenAsync(
            tenantId, period.Start, period.End, cancellationToken);

        var charged = invoices.Aggregate(Money.Zero, (total, invoice) => total.Add(invoice.VatTotal));
        var givenBack = creditNotes.Aggregate(Money.Zero, (total, note) => total.Add(note.VatTotal));
        var dueDate = period.EfilingDueDate;

        return new CurrentVatPeriodResponse(
            CurrentVatPeriodStatus.Ready,
            new VatPeriodSummary(
                category.ToString(),
                period.Start,
                period.End,
                dueDate,
                dueDate.DayNumber - today.DayNumber,
                charged.Subtract(givenBack).Amount.ToString("F2", CultureInfo.InvariantCulture),
                invoices.Count,
                creditNotes.Count));
    }
}
