import { HttpErrorResponse } from '@angular/common/http';
import { WritableSignal, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Subject, of } from 'rxjs';
import { Account } from '@core/models/auth.model';
import { TenantResponse, UpdateVatCategoryRequest } from '@core/models/tenant.model';
import { AccountService } from '@core/services/account.service';
import { TenantService } from '@core/services/tenant.service';
import { CompanySettings } from './company-settings';

const tenant: TenantResponse = {
  id: 'tenant-1',
  companyName: 'Acme Ltd',
  tradingName: null,
  vatStatus: 'NotRegistered',
  vatNumber: null,
  vatCategory: null,
  address: '1 Main Road',
  bankName: null,
  bankAccountNumber: null,
  bankBranchCode: null,
};

const vatVendor: TenantResponse = { ...tenant, vatStatus: 'Registered', vatNumber: '4123456789' };

const refusedForEmail = () =>
  new HttpErrorResponse({ status: 403, error: { code: 'email_not_verified' } });

describe('CompanySettings', () => {
  let account: WritableSignal<Account | null>;
  let update: Subject<TenantResponse>;
  let mine: TenantResponse;
  let vatCategoryUpdate: Subject<TenantResponse>;
  let vatCategorySent: UpdateVatCategoryRequest | undefined;

  beforeEach(() => {
    account = signal<Account | null>(null);
    mine = tenant;
    vatCategorySent = undefined;
    TestBed.configureTestingModule({
      imports: [CompanySettings],
      providers: [
        {
          provide: TenantService,
          useValue: {
            getMine: () => of(mine),
            updateProfile: () => (update = new Subject<TenantResponse>()),
            updateVatCategory: (request: UpdateVatCategoryRequest) => {
              vatCategorySent = request;
              return (vatCategoryUpdate = new Subject<TenantResponse>());
            },
          },
        },
        { provide: AccountService, useValue: { account } },
        provideRouter([]),
      ],
    });
  });

  function render() {
    const fixture = TestBed.createComponent(CompanySettings);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;

    const save = () => {
      const address = element.querySelector<HTMLTextAreaElement>('#address')!;
      address.value = '2 Long Street';
      address.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      element.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
      fixture.detectChanges();
    };

    return { fixture, save, text: () => element.textContent ?? '' };
  }

  it('tells someone whose email is not confirmed that banking details wait for it', () => {
    account.set({ email: 'a@b.co.za', emailVerified: false });

    const { text } = render();

    expect(text()).toContain('Confirm your email address to change banking details');
  });

  it('says nothing about it once the email is confirmed', () => {
    account.set({ email: 'a@b.co.za', emailVerified: true });

    const { text } = render();

    expect(text()).not.toContain('Confirm your email address');
  });

  it('says nothing about it while the account is not yet known', () => {
    const { text } = render();

    expect(text()).not.toContain('Confirm your email address');
  });

  it('says so when the changes were saved', () => {
    const { fixture, save, text } = render();

    save();
    update.next(tenant);
    update.complete();
    fixture.detectChanges();

    expect(text()).toContain('Saved.');
  });

  it('explains plainly why banking details were refused for an unconfirmed email', () => {
    const { fixture, save, text } = render();

    save();
    update.error(refusedForEmail());
    fixture.detectChanges();

    expect(text()).toContain('Confirm your email address first');
    expect(text()).not.toContain('Saved.');
  });

  it('says plainly that saving failed for any other reason', () => {
    const { fixture, save, text } = render();

    save();
    update.error(new HttpErrorResponse({ status: 500 }));
    fixture.detectChanges();

    expect(text()).toContain('Could not save. Please try again.');
  });

  it('clears an old message when the person tries again', () => {
    const { fixture, save, text } = render();

    save();
    update.error(new HttpErrorResponse({ status: 500 }));
    fixture.detectChanges();
    save();

    expect(text()).not.toContain('Could not save');
  });

  describe('VAT category', () => {
    function renderVatVendor(stored: TenantResponse = vatVendor) {
      mine = stored;
      const rendered = render();
      const element = rendered.fixture.nativeElement as HTMLElement;
      const saveCategory = () => {
        element
          .querySelector<HTMLButtonElement>(
            'section[aria-labelledby="vat-category-heading"] button',
          )!
          .click();
        rendered.fixture.detectChanges();
      };
      const choose = (category: string) => {
        element.querySelector<HTMLInputElement>(`#vatCategory-${category}`)!.click();
        rendered.fixture.detectChanges();
      };
      return { ...rendered, element, saveCategory, choose };
    }

    it('is not offered to a business that is not VAT registered', () => {
      const { text } = render();

      expect(text()).not.toContain('VAT category');
    });

    it('shows a stored category read-only until the person chooses to change it', () => {
      const { fixture, element, text } = renderVatVendor({ ...vatVendor, vatCategory: 'B' });

      expect(text()).toContain('Category B · Set by SARS');
      expect(element.querySelector('#vatCategory-B')).toBeNull();

      element
        .querySelector<HTMLButtonElement>('section[aria-labelledby="vat-category-heading"] button')!
        .click();
      fixture.detectChanges();

      expect(element.querySelector<HTMLInputElement>('#vatCategory-B')!.checked).toBe(true);
    });

    it('saves the chosen category and says so', () => {
      const { fixture, choose, saveCategory, text } = renderVatVendor();

      choose('A');
      saveCategory();
      vatCategoryUpdate.next({ ...vatVendor, vatCategory: 'A' });
      vatCategoryUpdate.complete();
      fixture.detectChanges();

      expect(vatCategorySent).toEqual({ vatCategory: 'A' });
      expect(text()).toContain('Saved.');
    });

    it('says plainly when the category could not be saved', () => {
      const { fixture, choose, saveCategory, text } = renderVatVendor();

      choose('B');
      saveCategory();
      vatCategoryUpdate.error(new HttpErrorResponse({ status: 500 }));
      fixture.detectChanges();

      expect(text()).toContain('Could not save the VAT category');
    });
  });
});
