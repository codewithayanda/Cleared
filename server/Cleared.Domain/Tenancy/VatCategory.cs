namespace Cleared.Domain.Tenancy;

// SARS tax-period category. A and B both file every two months: A's periods end in odd
// months, B's in even months. Other categories (C monthly, D, E, F) are not supported yet.
public enum VatCategory
{
    A,
    B,
}
