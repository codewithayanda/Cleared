using Cleared.Domain.Common;

namespace Cleared.Domain.Tenancy;

public sealed class Customer : Entity
{
    public Guid TenantId { get; }
    public string Name { get; private set; }
    public string? VatNumber { get; private set; }
    public string? Email { get; private set; }

    // Required on a tax invoice's recipient details (VAT Act s20(4)); see InvoiceService's
    // tax-invoice validation. Free text, not a structured value object: it is only ever
    // printed, never parsed or geocoded.
    public string? Address { get; private set; }

    // Private setter, not a constructor parameter. See InvoiceLineItem.UnitPrice.
    public DateTimeOffset CreatedAt { get; private set; }

    //For archived customers, we keep the details but mark them as archived. This is to avoid
    //losing historical data while still indicating that the customer is no longer active.
    public bool IsArchived { get; private set; }

    // Null means no customer default is configured; zero means payment is due on receipt.
    public int? PaymentTermsDays { get; private set; }

    private Customer(
        Guid id, Guid tenantId, string name, string? vatNumber, string? email, string? address, int? paymentTermsDays, bool isArchived)
        : base(id)
    {
        TenantId = tenantId;
        Name = name;
        VatNumber = vatNumber;
        Email = email;
        Address = address;
        PaymentTermsDays = paymentTermsDays;
        IsArchived = isArchived;
    }

    public static Customer Create(
        Guid id,
        Guid tenantId,
        string name,
        DateTimeOffset createdAt,
        string? vatNumber = null,
        string? email = null,
        string? address = null,
        int? paymentTermsDays = null,
        bool isArchived = false)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("A customer must belong to a tenant.", nameof(tenantId));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A customer must have a name.", nameof(name));
        }

        RequireValidEmail(email);
        RequireValidPaymentTermsDays(paymentTermsDays);

        return new Customer(id, tenantId, name, vatNumber, email, address, paymentTermsDays, isArchived)
        {
            CreatedAt = createdAt,
        };
    }

    public void UpdateDetails(string name, string? vatNumber = null, string? email = null, string? address = null, int? paymentTermsDays = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A customer must have a name.", nameof(name));
        }

        RequireValidEmail(email);
        RequireValidPaymentTermsDays(paymentTermsDays);

        Name = name;
        VatNumber = vatNumber;
        Email = email;
        Address = address;
        PaymentTermsDays = paymentTermsDays;
    }

    public void SetPaymentTerms(int? paymentTermsDays)
    {
        RequireValidPaymentTermsDays(paymentTermsDays);
        PaymentTermsDays = paymentTermsDays;
    }

    public void Archive()
    {
        if(IsArchived)
        {
            throw new InvalidOperationException("Customer is already archived.");
        }

        IsArchived = true;
    }

    public void Restore()
    {
        if (!IsArchived)
        {
            throw new InvalidOperationException("Customer is not archived.");
        }
        IsArchived = false;
    }

    // No email is fine. A blank one is not: absent means null.
    private static void RequireValidEmail(string? email)
    {
        if (email is not null && !EmailAddressRule.IsValid(email))
        {
            throw new ArgumentException("A customer's email must be a valid email address.", nameof(email));
        }
    }

    private static void RequireValidPaymentTermsDays(int? paymentTermsDays)
    {
        if (paymentTermsDays is < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(paymentTermsDays), paymentTermsDays, "Payment terms cannot be a negative number of days.");
        }
    }
}
