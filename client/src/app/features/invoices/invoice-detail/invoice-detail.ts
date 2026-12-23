import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { InvoiceService } from '@core/services/invoice.service';
import { PaymentService } from '@core/services/payment.service';
import { Invoice, ProblemDetails, VatTreatment } from '@core/models/invoice.model';
import { Payment } from '@core/models/payment.model';
import { IdempotencyKey } from '@core/utils/idempotency-key';
import { StatusBadge } from '@shared/components/status-badge/status-badge';

const VAT_TREATMENT_LABELS: Record<VatTreatment, string> = {
  Standard: 'Standard',
  ZeroRated: 'Zero-rated',
  Exempt: 'Exempt',
  NotApplicable: 'N/A',
};

@Component({
  selector: 'app-invoice-detail',
  imports: [ReactiveFormsModule, RouterLink, StatusBadge, DatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './invoice-detail.html',
})
export class InvoiceDetail {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly invoiceService = inject(InvoiceService);
  private readonly paymentService = inject(PaymentService);
  private readonly fb = inject(FormBuilder);
  protected readonly returnToCustomerId = this.route.snapshot.queryParamMap.get('fromCustomer');

  // One key per action. A retry after an error reuses it, and a success renews it.
  private readonly issueKey = new IdempotencyKey();
  private readonly paymentKey = new IdempotencyKey();

  protected readonly invoice = signal<Invoice | null>(null);
  protected readonly loading = signal(true);
  protected readonly payments = signal<Payment[]>([]);
  protected readonly issuing = signal(false);
  protected readonly showIssueForm = signal(false);
  protected readonly issueError = signal<string | null>(null);
  protected readonly issueErrorFields = signal<string[] | null>(null);

  protected readonly showPaymentForm = signal(false);
  protected readonly recordingPayment = signal(false);
  protected readonly paymentError = signal<string | null>(null);

  protected readonly showDeleteConfirm = signal(false);
  protected readonly deleting = signal(false);
  protected readonly deleteError = signal<string | null>(null);

  protected readonly downloadingPdf = signal(false);

  // Mirrors Invoice.RecordPaymentTotal's guard: Draft, Paid and Cancelled can't take one.
  protected readonly canRecordPayment = computed(() => {
    const status = this.invoice()?.status;
    return status === 'Issued' || status === 'PartiallyPaid';
  });

  // "0.150000" -> "15". The rate is a fraction snapshotted at issue (see VatRate) and is
  // never recomputed; this only formats it.
  protected readonly vatRatePercentage = computed(() => {
    const rate = this.invoice()?.vatRateApplied;
    return rate ? (Number(rate) * 100).toFixed(0) : null;
  });

  protected readonly issueForm = this.fb.nonNullable.group({
    issueDate: [today(), Validators.required],
    dueDate: [inDays(30), Validators.required],
  });

  protected readonly paymentForm = this.fb.nonNullable.group({
    amount: [0, [Validators.required, Validators.min(0.01)]],
    receivedAt: [today(), Validators.required],
    reference: [''],
  });

  constructor() {
    const id = this.route.snapshot.paramMap.get('id')!;
    this.load(id);
  }

  private load(id: string): void {
    this.loading.set(true);
    this.invoiceService.getById(id).subscribe({
      next: (invoice) => {
        this.invoice.set(invoice);
        if (invoice.status === 'Draft') {
          this.issueForm.setValue({
            issueDate: today(),
            dueDate: inDays(invoice.paymentTermsDays ?? 30),
          });
        }
        this.loading.set(false);

        // A draft can't have payments, so skip the call rather than render an empty table.
        if (invoice.status !== 'Draft') {
          this.paymentService.list(id).subscribe((payments) => this.payments.set(payments));
        }
      },
      error: () => this.loading.set(false),
    });
  }

  protected treatmentLabel(treatment: VatTreatment): string {
    return VAT_TREATMENT_LABELS[treatment];
  }

  protected confirmIssue(): void {
    const current = this.invoice();
    if (!current || this.issueForm.invalid) {
      return;
    }

    this.issuing.set(true);
    this.issueError.set(null);
    this.issueErrorFields.set(null);

    this.invoiceService
      .issue(current.id, this.issueForm.getRawValue(), this.issueKey.value)
      .subscribe({
        next: (updated) => {
          this.issueKey.renew();
          this.invoice.set(updated);
          this.issuing.set(false);
          this.showIssueForm.set(false);
        },
        error: (error: unknown) => {
          this.issuing.set(false);

          const problem =
            error instanceof HttpErrorResponse ? (error.error as ProblemDetails) : null;
          this.issueError.set(problem?.detail ?? 'Something went wrong issuing this invoice.');
          this.issueErrorFields.set(problem?.missingFields ?? null);
        },
      });
  }

  protected confirmDelete(): void {
    const current = this.invoice();
    if (!current) {
      return;
    }

    this.deleting.set(true);
    this.deleteError.set(null);

    this.invoiceService.delete(current.id).subscribe({
      next: () => this.router.navigateByUrl('/invoices'),
      error: (error: unknown) => {
        const status = error instanceof HttpErrorResponse ? error.status : 0;

        // Already gone: deleted from another tab, or by an earlier try whose answer never arrived. The
        // draft is not there, which is what was asked for.
        if (status === 404) {
          this.router.navigateByUrl('/invoices');
          return;
        }

        this.deleting.set(false);
        this.deleteError.set(
          status === 409
            ? 'This invoice has been issued, so it can no longer be deleted. Issued invoices are corrected with a credit note.'
            : 'Could not delete the draft. Please try again.',
        );
      },
    });
  }

  protected confirmPayment(): void {
    const current = this.invoice();
    if (!current || this.paymentForm.invalid) {
      return;
    }

    this.recordingPayment.set(true);
    this.paymentError.set(null);

    const { amount, receivedAt, reference } = this.paymentForm.getRawValue();

    this.paymentService
      .record(
        current.id,
        { amount: amount.toFixed(2), receivedAt, reference: reference || null },
        this.paymentKey.value,
      )
      .subscribe({
        next: () => {
          this.paymentKey.renew();
          this.recordingPayment.set(false);
          this.showPaymentForm.set(false);
          this.paymentForm.reset({ amount: 0, receivedAt: today(), reference: '' });
          this.load(current.id);
        },
        error: (error: unknown) => {
          this.recordingPayment.set(false);

          const problem =
            error instanceof HttpErrorResponse ? (error.error as ProblemDetails) : null;
          this.paymentError.set(problem?.detail ?? 'Something went wrong recording this payment.');
        },
      });
  }

  // Opened in a new tab rather than downloaded, so the Owner can read the PDF inline first.
  // The tab must be opened synchronously in the same tick as the click and redirected when
  // the blob arrives: window.open() inside the subscribe callback runs after the HTTP
  // round-trip, and popup blockers kill that silently.
  protected viewPdf(): void {
    const current = this.invoice();
    if (!current) {
      return;
    }

    const pdfWindow = window.open('', '_blank');

    this.downloadingPdf.set(true);

    this.invoiceService.downloadPdf(current.id).subscribe({
      next: (blob) => {
        this.downloadingPdf.set(false);
        const url = URL.createObjectURL(blob);
        if (pdfWindow) {
          pdfWindow.location.href = url;
        }
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: () => {
        this.downloadingPdf.set(false);
        pdfWindow?.close();
      },
    });
  }
}

function today(): string {
  return new Date().toISOString().slice(0, 10);
}

function inDays(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() + days);
  return date.toISOString().slice(0, 10);
}
