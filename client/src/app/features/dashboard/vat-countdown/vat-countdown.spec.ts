import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { CurrentVatPeriodResponse, VatPeriodSummary } from '@core/models/vat.model';
import { VatService } from '@core/services/vat.service';
import { VatCountdown } from './vat-countdown';

const ready = (overrides: Partial<VatPeriodSummary> = {}): CurrentVatPeriodResponse => ({
  status: 'Ready',
  period: {
    category: 'A',
    start: '2026-12-01',
    end: '2027-01-31',
    dueDate: '2027-02-26',
    daysUntilDue: 64,
    outputTax: '14124.00',
    invoiceCount: 2,
    creditNoteCount: 0,
    ...overrides,
  },
});

describe('VatCountdown', () => {
  function render(response: Observable<CurrentVatPeriodResponse>) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: VatService, useValue: { getCurrentPeriod: () => response } },
      ],
    });
    const fixture = TestBed.createComponent(VatCountdown);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    return {
      element,
      text: () => element.textContent?.replace(/\s+/g, ' ') ?? '',
      ring: () => element.querySelectorAll('circle')[1],
    };
  }

  it('shows the due date, period, days left and output tax', () => {
    const { text } = render(of(ready()));

    expect(text()).toContain('Due 26 Feb 2027');
    expect(text()).toContain('Period 1 Dec to 31 Jan');
    expect(text()).toContain('64days');
    expect(text()).toContain('R14 124.00');
  });

  it('fills the ring by how much of the period has passed', () => {
    // Today is 24 Dec: 23 of the period's 62 days have gone.
    const { ring } = render(of(ready()));
    const length = Number(ring().getAttribute('stroke-dasharray'));
    const offset = Number(ring().getAttribute('stroke-dashoffset'));

    expect(1 - offset / length).toBeCloseTo(23 / 62, 5);
  });

  it.each([
    [15, 'stroke-gold-500'],
    [14, 'stroke-amber-500'],
    [3, 'stroke-amber-500'],
    [2, 'stroke-status-overdue'],
  ])('colours the ring for %i days left', (daysUntilDue, colour) => {
    const { ring } = render(of(ready({ daysUntilDue })));

    expect(ring().getAttribute('class')).toContain(colour);
  });

  it('asks for a VAT category with a link to settings when none is set', () => {
    const { text, element } = render(of({ status: 'CategoryNotSet', period: null }));

    expect(text()).toContain('Choose your VAT category');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/settings/company');
  });

  it('says there is nothing to file when the business is not registered', () => {
    const { text } = render(of({ status: 'NotRegistered', period: null }));

    expect(text()).toContain('not registered for VAT');
  });

  it('says so when the period cannot be loaded', () => {
    const { text } = render(throwError(() => new Error('down')));

    expect(text()).toContain('could not be loaded');
  });
});
