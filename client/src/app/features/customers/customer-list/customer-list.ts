import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { CustomerService } from '@core/services/customer.service';
import { ToastService } from '@core/services/toast.service';
import { Customer } from '@core/models/customer.model';
import { EmptyState } from '@shared/components/empty-state/empty-state';

@Component({
  selector: 'app-customer-list',
  imports: [RouterLink, EmptyState],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './customer-list.html',
})
export class CustomerList {
  private readonly customerService = inject(CustomerService);
  private readonly toasts = inject(ToastService);
  private readonly customers = signal<Customer[]>([]);

  protected readonly loading = signal(true);
  protected readonly showingArchived = signal(false);
  protected readonly hasCustomers = computed(() => this.customers().length > 0);
  protected readonly archivedCount = computed(
    () => this.customers().filter((customer) => customer.isArchived).length,
  );
  protected readonly activeCount = computed(() => this.customers().length - this.archivedCount());
  protected readonly visibleCustomers = computed(() =>
    this.customers().filter((customer) => customer.isArchived === this.showingArchived()),
  );
  protected readonly savingId = signal<string | null>(null);
  protected readonly loadError = signal(false);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.loadError.set(false);
    this.customerService
      .list()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (customers) => this.customers.set(customers),
        error: () => this.loadError.set(true),
      });
  }

  protected changeArchiveStatus(customer: Customer): void {
    // Undo and Try again live on the toast, which stays clickable while a row is saving.
    if (this.savingId() !== null) {
      return;
    }

    const action = customer.isArchived ? 'restore' : 'archive';
    this.savingId.set(customer.id);

    this.customerService[action](customer.id)
      .pipe(finalize(() => this.savingId.set(null)))
      .subscribe({
        next: (updated) => {
          this.customers.update((customers) =>
            customers.map((item) => (item.id === updated.id ? updated : item)),
          );
          this.toasts.success(`${updated.name} ${updated.isArchived ? 'archived' : 'restored'}.`, {
            label: 'Undo',
            run: () => this.changeArchiveStatus(updated),
          });
        },
        error: () =>
          this.toasts.error(`Could not ${action} ${customer.name}.`, {
            label: 'Try again',
            run: () => this.changeArchiveStatus(customer),
          }),
      });
  }
}
