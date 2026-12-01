import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TenancyApi } from '../../core/api/tenancy-api';
import { AuthProvider } from '../../core/auth/auth-provider';
import { FakeAuthProvider } from '../../core/auth/fake-auth-provider';
import { problemDetailsInterceptor } from '../../core/http/problem-details.interceptor';
import Onboarding, { APP_RELOAD } from './onboarding';

describe('Onboarding', () => {
  let backend: HttpTestingController;
  const reload = vi.fn();

  beforeEach(() => {
    reload.mockReset();
    TestBed.configureTestingModule({
      imports: [Onboarding],
      providers: [
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        { provide: APP_RELOAD, useValue: reload },
        { provide: AuthProvider, useValue: new FakeAuthProvider() },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => backend.verify());

  function render() {
    const fixture = TestBed.createComponent(Onboarding);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const input = element.querySelector('input')!;
    const submit = async (value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      element.querySelector('form')!.dispatchEvent(new Event('submit'));
      fixture.detectChanges();
      await fixture.whenStable();
    };
    return { fixture, element, input, submit };
  }

  it('labels the single field', () => {
    const { element } = render();

    expect(element.querySelector('mat-label')?.textContent).toBe('Organization name');
    expect(element.querySelectorAll('input')).toHaveLength(1);
  });

  it.each([
    ['', 'Enter the organization name.'],
    ['   ', 'Enter the organization name.'],
    ['A', 'Use 2 to 100 characters.'],
    ['a'.repeat(101), 'Use 2 to 100 characters.'],
    ['=cmd', 'Start with a letter or digit'],
    ['Acme\u0007Corp', 'Start with a letter or digit'],
  ])('rejects %j without calling the API', async (value, message) => {
    const { element, submit } = render();

    await submit(value);

    expect(element.querySelector('mat-error')?.textContent).toContain(message);
    backend.expectNone('/api/v1/tenancy/onboarding');
  });

  it.each(['Compañía Andina S.A.', 'Société Générale', 'Müller & Co.'])(
    'sends %j and reloads the app on success',
    async (name) => {
      const { submit } = render();

      await submit(name);
      const request = backend.expectOne('/api/v1/tenancy/onboarding');
      request.flush({ tenantId: 't', tenantName: name }, { status: 201, statusText: 'Created' });

      expect(request.request.body).toEqual({ organizationName: name });
      expect(reload).toHaveBeenCalledTimes(1);
    },
  );

  it.each([
    [201, { tenantId: 't', tenantName: 'Acme Pension Fund' }],
    [409, { title: 'Conflict', status: 409, code: 'Tenancy.AlreadyOnboarded' }],
  ])('forgets the cached /me before reloading after a %i', async (status, body) => {
    const clear = vi.spyOn(TestBed.inject(TenancyApi), 'clearCurrentTenant');
    const { submit } = render();

    await submit('Acme Pension Fund');
    backend.expectOne('/api/v1/tenancy/onboarding').flush(body, { status, statusText: 'x' });

    expect(clear).toHaveBeenCalledOnce();
    expect(clear.mock.invocationCallOrder[0]).toBeLessThan(reload.mock.invocationCallOrder[0]);
  });

  it('treats 409 Tenancy.AlreadyOnboarded as success', async () => {
    const { submit } = render();

    await submit('Acme Pension Fund');
    backend
      .expectOne('/api/v1/tenancy/onboarding')
      .flush(
        { title: 'Conflict', status: 409, code: 'Tenancy.AlreadyOnboarded' },
        { status: 409, statusText: 'Conflict' },
      );

    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('shows the API validation message in an alert', async () => {
    const { fixture, element, submit } = render();

    await submit('Acme Pension Fund');
    backend.expectOne('/api/v1/tenancy/onboarding').flush(
      {
        title: 'Validation failed',
        detail: 'The organization name must be 2 to 100 characters.',
        status: 400,
        code: 'Tenancy.Onboarding.InvalidOrganizationName',
      },
      { status: 400, statusText: 'Bad Request' },
    );
    fixture.detectChanges();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('Validation failed');
    expect(reload).not.toHaveBeenCalled();
  });

  it('shows a fixed sentence when the organization cap is reached', async () => {
    const { fixture, element, submit } = render();

    await submit('Acme Pension Fund');
    backend
      .expectOne('/api/v1/tenancy/onboarding')
      .flush(
        { title: 'Service unavailable', status: 503, code: 'Tenancy.CapacityReached' },
        { status: 503, statusText: 'Service Unavailable' },
      );
    fixture.detectChanges();

    expect(element.querySelector('[role="alert"]')?.textContent).toBe(
      'New organizations cannot be created right now. Try again later.',
    );
  });
});
