import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { CustomerDetailsResponse } from '@core/models/customer.model';
import { CustomerService } from '@core/services/customer.service';
import { ToastService } from '@core/services/toast.service';
import { RandPipe } from '@shared/pipes/rand.pipe';
import { StatusBadge } from '@shared/components/status-badge/status-badge';

@Component({
  selector: 'app-customer-detail',
  imports: [RouterLink, DatePipe, RandPipe, StatusBadge],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './customer-detail.html',
})
export class CustomerDetail {
  private readonly customerService = inject(CustomerService);
  private readonly toasts = inject(ToastService);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id')!;

  protected readonly details = signal<CustomerDetailsResponse | null>(null);
  protected readonly loading = signal(true);
  protected readonly notFound = signal(false);
  protected readonly loadError = signal(false);
  protected readonly saving = signal(false);

  protected readonly initials = computed(() =>
    (this.details()?.name ?? '')
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((word) => word[0].toUpperCase())
      .join(''),
  );

  // Issued and Partially Paid are the ones still owed. Whether one is late is the server's call.
  protected readonly unpaid = computed(() =>
    (this.details()?.invoices ?? []).filter(
      (invoice) => invoice.status === 'Issued' || invoice.status === 'PartiallyPaid',
    ),
  );
  protected readonly overdueCount = computed(
    () => this.unpaid().filter((invoice) => invoice.isOverdue).length,
  );
  protected readonly nextDue = computed(
    () =>
      this.unpaid()
        .map((invoice) => invoice.dueDate)
        .filter((date): date is string => date !== null)
        .sort()[0] ?? null,
  );

  protected readonly paysIn = computed(() => {
    const days = this.details()?.usualPaysInDays;

    if (days === null || days === undefined) {
      return null;
    }

    const rounded = Math.round(days);

    return rounded === 0 ? 'Same day' : `${rounded} ${rounded === 1 ? 'day' : 'days'}`;
  });

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.notFound.set(false);
    this.loadError.set(false);

    this.customerService
      .details(this.id)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (details) => this.details.set(details),
        error: (error: unknown) =>
          error instanceof HttpErrorResponse && error.status === 404
            ? this.notFound.set(true)
            : this.loadError.set(true),
      });
  }

  // Amounts are strings on the wire. This only asks "is there anything?", it never does sums.
  protected isMoreThanZero(amount: string): boolean {
    return Number(amount) > 0;
  }

  protected changeArchiveStatus(): void {
    const customer = this.details();

    if (!customer || this.saving()) {
      return;
    }

    const action = customer.isArchived ? 'restore' : 'archive';
    this.saving.set(true);

    this.customerService[action](customer.id)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: (updated) => {
          this.details.update((current) =>
            current ? { ...current, isArchived: updated.isArchived } : current,
          );
          this.toasts.success(`${updated.name} ${updated.isArchived ? 'archived' : 'restored'}.`, {
            label: 'Undo',
            run: () => this.changeArchiveStatus(),
          });
        },
        error: () =>
          this.toasts.error(`Could not ${action} ${customer.name}.`, {
            label: 'Try again',
            run: () => this.changeArchiveStatus(),
          }),
      });
  }
}
