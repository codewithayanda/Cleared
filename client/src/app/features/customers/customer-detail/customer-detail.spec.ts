import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { CustomerDetailsResponse } from '@core/models/customer.model';
import { CustomerService } from '@core/services/customer.service';
import { ToastService } from '@core/services/toast.service';
import { CustomerDetail } from './customer-detail';

const details = (overrides: Partial<CustomerDetailsResponse> = {}): CustomerDetailsResponse => ({
  id: 'c1',
  tenantId: 't1',
  name: 'Table Bay Hospitality',
  vatNumber: '4120456789',
  email: 'finance@tablebay.example',
  address: '2 Dock Road, Cape Town',
  isArchived: false,
  paymentTermsDays: 30,
  amountOwed: '36225.00',
  overdueAmount: '0.00',
  paidInLastTwelveMonths: '49450.00',
  usualPaysInDays: 26.6,
  invoices: [
    {
      id: 'i1',
      status: 'Issued',
      documentType: 'TaxInvoice',
      number: 'INV-2026-0021',
      issueDate: '2026-12-05',
      dueDate: '2027-01-04',
      total: '36225.00',
      amountPaid: '0.00',
      balanceDue: '36225.00',
      isOverdue: false,
    },
  ],
  ...overrides,
});

describe('CustomerDetail', () => {
  function render(
    response: Observable<CustomerDetailsResponse>,
    actions: Partial<Pick<CustomerService, 'archive' | 'restore'>> = {},
  ) {
    const load = vi.fn(() => response);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'c1' }) } },
        },
        { provide: CustomerService, useValue: { details: load, ...actions } },
      ],
    });
    const fixture = TestBed.createComponent(CustomerDetail);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    return {
      element,
      load,
      text: () => element.textContent?.replace(/\s+/g, ' ') ?? '',
      button: (label: string) =>
        [...element.querySelectorAll<HTMLButtonElement>('button')].find((button) =>
          button.textContent?.includes(label),
        )!,
      refresh: () => fixture.detectChanges(),
    };
  }

  it('loads the customer named in the address and shows their numbers and invoices', () => {
    const { load, text, element } = render(of(details()));

    expect(load).toHaveBeenCalledWith('c1');
    expect(text()).toContain('Table Bay Hospitality');
    expect(text()).toContain('R36 225.00');
    expect(text()).toContain('27 days');
    expect(text()).toContain('Terms are 30 days');
    expect(element.querySelector('tbody a')?.getAttribute('href')).toBe(
      '/invoices/i1?fromCustomer=c1',
    );
  });

  it('says plainly when there is no such customer, rather than showing an error', () => {
    const { text } = render(throwError(() => new HttpErrorResponse({ status: 404 })));

    expect(text()).toContain('Customer not found');
  });

  it('offers to try again when loading fails for another reason', () => {
    const { text, button, load } = render(throwError(() => new HttpErrorResponse({ status: 500 })));

    expect(text()).toContain('We could not load this customer');

    button('Try again').click();
    expect(load).toHaveBeenCalledTimes(2);
  });

  it('archives the customer, hides New invoice, and offers Undo', () => {
    const archive = vi.fn(() => of({ ...details(), isArchived: true }));
    const { text, button, refresh } = render(of(details()), { archive });

    expect(text()).toContain('New invoice');

    button('Archive').click();
    refresh();

    expect(archive).toHaveBeenCalledWith('c1');
    expect(text()).toContain('This customer is archived');
    expect(text()).not.toContain('New invoice');
    expect(TestBed.inject(ToastService).toast()).toMatchObject({
      message: 'Table Bay Hospitality archived.',
      action: { label: 'Undo' },
    });
  });
});
