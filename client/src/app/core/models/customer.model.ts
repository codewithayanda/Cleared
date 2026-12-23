import { InvoiceStatus } from './invoice.model';

export interface CreateCustomerRequest {
  name: string;
  vatNumber: string | null;
  email: string | null;
  address: string | null;
  paymentTermsDays: number | null;
}

// Changing a customer takes the same details as adding one.
export type UpdateCustomerRequest = CreateCustomerRequest;

export interface Customer {
  id: string;
  tenantId: string;
  name: string;
  vatNumber: string | null;
  email: string | null;
  address: string | null;
  paymentTermsDays: number | null;
  isArchived: boolean;
}

export interface CustomerInvoiceRowResponse {
  id: string;
  status: InvoiceStatus;
  documentType: string | null;
  number: string | null;
  issueDate: string | null; // ISO date, e.g. "2026-11-05"
  dueDate: string | null; // ISO date
  total: string; // money as string, never a JSON number
  amountPaid: string;
  balanceDue: string;
  isOverdue: boolean;
}

export interface CustomerDetailsResponse {
  id: string;
  tenantId: string;
  name: string;
  vatNumber: string | null;
  email: string | null;
  address: string | null;
  isArchived: boolean;
  paymentTermsDays: number | null;
  amountOwed: string;
  overdueAmount: string;
  paidInLastTwelveMonths: string;
  usualPaysInDays: number | null;
  invoices: CustomerInvoiceRowResponse[];
}
