import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CurrentVatPeriodResponse } from '@core/models/vat.model';
import { VatService } from '@core/services/vat.service';
import { RandPipe } from '@shared/pipes/rand.pipe';

const RING_RADIUS = 28;
const RING_LENGTH = 2 * Math.PI * RING_RADIUS;
const DAY_MS = 86_400_000;

function toUtcMs(isoDate: string): number {
  return Date.parse(`${isoDate}T00:00:00Z`);
}

@Component({
  selector: 'app-vat-countdown',
  imports: [DatePipe, RouterLink, RandPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './vat-countdown.html',
})
export class VatCountdown {
  private readonly vatService = inject(VatService);

  protected readonly ringRadius = RING_RADIUS;
  protected readonly ringLength = RING_LENGTH;

  protected readonly response = signal<CurrentVatPeriodResponse | null>(null);
  protected readonly loadError = signal(false);
  protected readonly period = computed(() => this.response()?.period ?? null);

  // How much of the period has passed, 0 to 1. "Today" is worked out from the server's own
  // dueDate and daysUntilDue so the ring and the day count can never disagree.
  protected readonly progress = computed(() => {
    const period = this.period();
    if (!period) {
      return 0;
    }

    const start = toUtcMs(period.start);
    const end = toUtcMs(period.end) + DAY_MS;
    const today = toUtcMs(period.dueDate) - period.daysUntilDue * DAY_MS;

    return Math.min(1, Math.max(0, (today - start) / (end - start)));
  });

  protected readonly ringOffset = computed(() => RING_LENGTH * (1 - this.progress()));

  protected readonly ringColour = computed(() => {
    const days = this.period()?.daysUntilDue ?? Infinity;
    if (days < 3) {
      return 'stroke-status-overdue';
    }
    return days <= 14 ? 'stroke-amber-500' : 'stroke-gold-500';
  });

  constructor() {
    this.vatService.getCurrentPeriod().subscribe({
      next: (response) => this.response.set(response),
      error: () => this.loadError.set(true),
    });
  }
}
