import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { VatCategory } from '@core/models/auth.model';
import { AccountService } from '@core/services/account.service';
import { TenantService } from '@core/services/tenant.service';

interface ProfileValue {
  address: string;
  bankName: string;
  bankAccountNumber: string;
  bankBranchCode: string;
}

const EMPTY_PROFILE: ProfileValue = {
  address: '',
  bankName: '',
  bankAccountNumber: '',
  bankBranchCode: '',
};

@Component({
  selector: 'app-company-settings',
  imports: [ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './company-settings.html',
})
export class CompanySettings {
  private readonly fb = inject(FormBuilder);
  private readonly tenantService = inject(TenantService);

  protected readonly accounts = inject(AccountService);

  protected readonly sections = [
    { label: 'Company and banking', available: true },
    { label: 'Invoice defaults', available: false },
    { label: 'Account and security', available: false },
    { label: 'Team', available: false },
    { label: 'Your data', available: false },
  ] as const;

  protected readonly loading = signal(true);
  protected readonly saving = signal(false);
  protected readonly saved = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly companyName = signal('');
  protected readonly tradingName = signal<string | null>(null);
  protected readonly vatStatus = signal('');
  protected readonly vatNumber = signal<string | null>(null);

  protected readonly vatCategoryOptions: readonly { value: VatCategory; hint: string }[] = [
    { value: 'A', hint: 'Returns for periods ending Jan, Mar, May, Jul, Sep and Nov' },
    { value: 'B', hint: 'Returns for periods ending Feb, Apr, Jun, Aug, Oct and Dec' },
  ];
  protected readonly vatCategory = this.fb.control<VatCategory | null>(null);
  protected readonly storedVatCategory = signal<VatCategory | null>(null);
  protected readonly changingVatCategory = signal(false);
  protected readonly savingVatCategory = signal(false);
  protected readonly vatCategorySaved = signal(false);
  protected readonly vatCategoryError = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    address: [''],
    bankName: [''],
    bankAccountNumber: [''],
    bankBranchCode: [''],
  });

  // getRawValue, not value: the banking fields are disabled while they are locked, and a
  // disabled control is left out of value.
  protected readonly current = toSignal(
    this.form.valueChanges.pipe(map(() => this.form.getRawValue())),
    { initialValue: EMPTY_PROFILE },
  );
  private readonly stored = signal<ProfileValue>(EMPTY_PROFILE);

  protected readonly unsavedChanges = computed(() => {
    const current = this.current();
    const stored = this.stored();
    return (Object.keys(stored) as (keyof ProfileValue)[]).filter(
      (field) => current[field].trim() !== stored[field].trim(),
    ).length;
  });

  protected readonly bankingLocked = computed(
    () => this.accounts.account()?.emailVerified === false,
  );
  protected readonly changingAccountNumber = signal(false);
  protected readonly maskedAccountNumber = computed(() =>
    maskAccountNumber(this.stored().bankAccountNumber),
  );

  protected readonly previewAddress = computed(() =>
    this.current()
      .address.split('\n')
      .map((line) => line.trim())
      .filter(Boolean)
      .join(', '),
  );
  protected readonly previewAccountNumber = computed(() =>
    maskAccountNumber(this.current().bankAccountNumber),
  );

  constructor() {
    effect(() => {
      const locked = this.bankingLocked();
      for (const name of ['bankName', 'bankAccountNumber', 'bankBranchCode'] as const) {
        const control = this.form.controls[name];
        if (locked) {
          control.disable({ emitEvent: false });
        } else {
          control.enable({ emitEvent: false });
        }
      }
    });

    this.tenantService.getMine().subscribe({
      next: (tenant) => {
        this.companyName.set(tenant.companyName);
        this.tradingName.set(tenant.tradingName);
        this.vatStatus.set(tenant.vatStatus);
        this.vatNumber.set(tenant.vatNumber);
        this.vatCategory.setValue(tenant.vatCategory);
        this.storedVatCategory.set(tenant.vatCategory);
        this.loadProfile({
          address: tenant.address ?? '',
          bankName: tenant.bankName ?? '',
          bankAccountNumber: tenant.bankAccountNumber ?? '',
          bankBranchCode: tenant.bankBranchCode ?? '',
        });
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  protected submit(): void {
    if (this.form.invalid) {
      return;
    }

    const { address, bankName, bankAccountNumber, bankBranchCode } = this.form.getRawValue();

    this.saving.set(true);
    this.saved.set(false);
    this.errorMessage.set(null);

    this.tenantService
      .updateProfile({
        address: address || null,
        bankName: bankName || null,
        bankAccountNumber: bankAccountNumber || null,
        bankBranchCode: bankBranchCode || null,
      })
      .subscribe({
        next: (tenant) => {
          this.loadProfile({
            address: tenant.address ?? '',
            bankName: tenant.bankName ?? '',
            bankAccountNumber: tenant.bankAccountNumber ?? '',
            bankBranchCode: tenant.bankBranchCode ?? '',
          });
          this.changingAccountNumber.set(false);
          this.saving.set(false);
          this.saved.set(true);
        },
        error: (error: unknown) => {
          this.saving.set(false);
          this.errorMessage.set(
            emailNotConfirmed(error)
              ? 'Confirm your email address first. Banking details can be changed only after that.'
              : 'Could not save. Please try again.',
          );
        },
      });
  }

  protected discard(): void {
    this.loadProfile(this.stored());
    this.changingAccountNumber.set(false);
    this.saved.set(false);
    this.errorMessage.set(null);
  }

  protected startChangingVatCategory(): void {
    this.vatCategorySaved.set(false);
    this.changingVatCategory.set(true);
  }

  protected cancelChangingVatCategory(): void {
    this.vatCategory.setValue(this.storedVatCategory());
    this.vatCategoryError.set(null);
    this.changingVatCategory.set(false);
  }

  protected saveVatCategory(): void {
    this.savingVatCategory.set(true);
    this.vatCategorySaved.set(false);
    this.vatCategoryError.set(null);

    this.tenantService.updateVatCategory({ vatCategory: this.vatCategory.value }).subscribe({
      next: (tenant) => {
        this.vatCategory.setValue(tenant.vatCategory);
        this.storedVatCategory.set(tenant.vatCategory);
        this.changingVatCategory.set(false);
        this.savingVatCategory.set(false);
        this.vatCategorySaved.set(true);
      },
      error: () => {
        this.savingVatCategory.set(false);
        this.vatCategoryError.set('Could not save the VAT category. Please try again.');
      },
    });
  }

  private loadProfile(profile: ProfileValue): void {
    this.stored.set(profile);
    this.form.setValue(profile);
  }
}

// Only the last digits are shown on screen. The PDF itself prints the full number.
function maskAccountNumber(accountNumber: string): string {
  const digits = accountNumber.trim();
  return digits.length <= 4 ? digits : `•••• ${digits.slice(-4)}`;
}

// The API refuses a change to banking details with this code until the email has been confirmed.
function emailNotConfirmed(error: unknown): boolean {
  return (
    error instanceof HttpErrorResponse &&
    error.status === 403 &&
    (error.error as { code?: string } | null)?.code === 'email_not_verified'
  );
}
