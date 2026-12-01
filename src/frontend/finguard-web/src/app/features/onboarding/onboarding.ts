import { DOCUMENT } from '@angular/common';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  InjectionToken,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { finalize } from 'rxjs';
import { ALREADY_ONBOARDED, TenancyApi } from '../../core/api/tenancy-api';
import { ApiError } from '../../core/http/api-error';
import { errorMessage } from '../../core/http/problem-details.interceptor';

export const CAPACITY_REACHED = 'Tenancy.CapacityReached';

/** A full page load of the app root, so the toolbar and every page start again with the new organization. */
export const APP_RELOAD = new InjectionToken<() => void>('APP_RELOAD', {
  factory: () => {
    const document = inject(DOCUMENT);
    return () => document.location.assign('/');
  },
});

const CAPACITY_MESSAGE = 'New organizations cannot be created right now. Try again later.';

// Mirrors the API rule for fast feedback only; the API decides (D-104, D-373).
const NAME_PATTERN = /^[\p{L}\p{Nd}][\p{L}\p{M}\p{Nd} .,&'()-]{1,99}$/u;

function organizationName(control: AbstractControl<string>): ValidationErrors | null {
  const name = control.value.normalize('NFC').trim();
  if (name === '') {
    return { required: true };
  }
  if (name.length < 2 || name.length > 100) {
    return { length: true };
  }
  return NAME_PATTERN.test(name) ? null : { characters: true };
}

/** One field: the organization (tenant) name for a signed-in user without one (D-373). */
@Component({
  selector: 'app-onboarding',
  imports: [ReactiveFormsModule, MatButton, MatError, MatFormField, MatHint, MatInput, MatLabel],
  templateUrl: './onboarding.html',
  styleUrl: './onboarding.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class Onboarding {
  private readonly tenancy = inject(TenancyApi);
  private readonly reload = inject(APP_RELOAD);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly name = new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, organizationName],
  });
  protected readonly form = new FormGroup({ name: this.name });
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    this.name.markAsTouched();
    if (this.name.invalid || this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.tenancy
      .onboard(this.name.value)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => this.done(),
        error: (error: unknown) => {
          // Already onboarded (a double submit or another tab): the organization exists, so this is success.
          if (error instanceof ApiError && error.code === ALREADY_ONBOARDED) {
            this.done();
          } else if (error instanceof ApiError && error.code === CAPACITY_REACHED) {
            this.error.set(CAPACITY_MESSAGE);
          } else {
            this.error.set(errorMessage(error));
          }
        },
      });
  }

  /** The cached `/me` still says NotProvisioned: forget it, or `provisionedGuard` would send the user back here. */
  private done(): void {
    this.tenancy.clearCurrentTenant();
    this.reload();
  }
}
