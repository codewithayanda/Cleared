namespace Cleared.Application.Vat;

public enum CurrentVatPeriodStatus
{
    // The period, its due date and the output tax so far are filled in.
    Ready,

    // Not registered for VAT, so there is no return to file.
    NotRegistered,

    // Registered, but the SARS category is not set, so the period cannot be worked out.
    CategoryNotSet,
}

// Always a 200, so the dashboard can show a prompt instead of an error. Period is null unless Ready.
public sealed record CurrentVatPeriodResponse(CurrentVatPeriodStatus Status, VatPeriodSummary? Period);

// OutputTax is VAT charged on invoices issued in the period, less VAT given back on credit notes
// issued in the period. It can be negative when more was credited than charged.
public sealed record VatPeriodSummary(
    string Category,
    DateOnly Start,
    DateOnly End,
    DateOnly DueDate,
    int DaysUntilDue,
    string OutputTax,
    int InvoiceCount,
    int CreditNoteCount);
