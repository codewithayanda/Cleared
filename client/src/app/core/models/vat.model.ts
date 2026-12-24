import { VatCategory } from '@core/models/auth.model';

export type CurrentVatPeriodStatus = 'Ready' | 'NotRegistered' | 'CategoryNotSet';

// Dates are "yyyy-MM-dd" and outputTax is a money string ("14124.00"), like every other amount.
export interface VatPeriodSummary {
  category: VatCategory;
  start: string;
  end: string;
  dueDate: string;
  daysUntilDue: number;
  outputTax: string;
  invoiceCount: number;
  creditNoteCount: number;
}

// period is only filled in when status is Ready.
export interface CurrentVatPeriodResponse {
  status: CurrentVatPeriodStatus;
  period: VatPeriodSummary | null;
}
