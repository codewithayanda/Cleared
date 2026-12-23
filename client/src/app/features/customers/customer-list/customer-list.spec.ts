import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';
import { Customer } from '@core/models/customer.model';
import { CustomerService } from '@core/services/customer.service';
import { ToastService } from '@core/services/toast.service';
import { CustomerList } from './customer-list';

const customer = (id: string, name: string): Customer => ({
  id,
  tenantId: 't1',
  name,
  vatNumber: null,
  email: null,
  address: null,
  paymentTermsDays: null,
  isArchived: false,
});

describe('CustomerList', () => {
  function render(customers: Customer[], actions?: Pick<CustomerService, 'archive' | 'restore'>) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: CustomerService, useValue: { list: () => of(customers), ...actions } },
      ],
    });
    const fixture = TestBed.createComponent(CustomerList);
    fixture.detectChanges();

    const element = fixture.nativeElement as HTMLElement;
    const click = (selector: string) => {
      element.querySelector<HTMLButtonElement>(selector)!.click();
      fixture.detectChanges();
    };

    return { element, click, refresh: () => fixture.detectChanges() };
  }

  it('gives every customer a link to change their details', () => {
    const { element } = render([customer('c1', 'Beta Co'), customer('c2', 'Gamma Ltd')]);

    const links = [...element.querySelectorAll<HTMLAnchorElement>('tbody a[href$="/edit"]')];

    expect(links.map((link) => link.getAttribute('href'))).toEqual([
      '/customers/c1/edit',
      '/customers/c2/edit',
    ]);
  });

  it('says which customer each link is for, to someone who cannot see the row', () => {
    const { element } = render([customer('c1', 'Beta Co')]);

    expect(element.querySelector('tbody a[href$="/edit"]')?.textContent).toContain('Edit Beta Co');
  });

  it('opens the customer page from their name', () => {
    const { element } = render([customer('c1', 'Beta Co')]);

    const link = element.querySelector<HTMLAnchorElement>('tbody a[href="/customers/c1"]');

    expect(link?.textContent?.trim()).toBe('Beta Co');
  });

  it('still welcomes someone with no customers', () => {
    const { element } = render([]);

    expect(element.textContent).toContain('No customers yet');
  });

  it('moves the customer between views only after the API confirms archive and restore', () => {
    const beta = customer('c1', 'Beta Co');
    const archiveResponse = new Subject<Customer>();
    const archive = vi.fn(() => archiveResponse);
    const restore = vi.fn(() => of(beta));
    const { element, click, refresh } = render([beta], { archive, restore });

    click('tbody button');
    expect(archive).toHaveBeenCalledWith('c1');
    expect(element.querySelector<HTMLButtonElement>('tbody button')?.disabled).toBe(true);
    archiveResponse.next({ ...beta, isArchived: true });
    archiveResponse.complete();
    refresh();
    expect(element.querySelector('tbody')).toBeNull();

    click('[role="tablist"] button:last-child');
    expect(element.querySelector('tbody button')?.textContent).toContain('Restore');
    click('tbody button');
    expect(restore).toHaveBeenCalledWith('c1');
    expect(element.querySelector('tbody')).toBeNull();

    click('[role="tablist"] button:first-child');
    expect(element.querySelector('tbody button')?.textContent).toContain('Archive');
  });

  it('keeps the customer in place and offers a retry if archiving fails', () => {
    const archiveResponse = new Subject<Customer>();
    const archive = vi.fn(() => archiveResponse);
    const { element, click, refresh } = render([customer('c1', 'Beta Co')], {
      archive,
      restore: vi.fn(),
    });
    const toasts = TestBed.inject(ToastService);

    click('tbody button');
    archiveResponse.error(new Error('Request failed'));
    refresh();

    expect(toasts.toast()).toMatchObject({ kind: 'error', message: 'Could not archive Beta Co.' });
    expect(element.querySelector<HTMLButtonElement>('tbody button')?.disabled).toBe(false);

    toasts.runAction();
    expect(archive).toHaveBeenCalledTimes(2);
  });

  it('undoes an archive from the toast', () => {
    const beta = customer('c1', 'Beta Co');
    const { element, click } = render([beta], {
      archive: () => of({ ...beta, isArchived: true }),
      restore: vi.fn(() => of(beta)),
    });
    const toasts = TestBed.inject(ToastService);

    click('tbody button');
    expect(toasts.toast()).toMatchObject({
      message: 'Beta Co archived.',
      action: { label: 'Undo' },
    });
    expect(element.querySelector('tbody')).toBeNull();

    toasts.runAction();
    expect(toasts.toast()?.message).toBe('Beta Co restored.');
  });
});
