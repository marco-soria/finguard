import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
  TestRequest,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { AuthProvider } from './core/auth/auth-provider';
import { AuthService } from './core/auth/auth.service';
import { FakeAuthProvider } from './core/auth/fake-auth-provider';
import { problemDetailsInterceptor } from './core/http/problem-details.interceptor';
import { APP_RELOAD } from './features/onboarding/onboarding';

const ME = '/api/v1/tenancy/me';

const provisioned = (request: TestRequest) =>
  request.flush({ tenantId: 't-1', tenantName: 'Acme Pension Fund' });

const notProvisioned = (request: TestRequest) =>
  request.flush(
    { title: 'Forbidden', status: 403, code: 'Tenancy.NotProvisioned' },
    { status: 403, statusText: 'Forbidden' },
  );

describe('app routes', () => {
  let provider: FakeAuthProvider;
  let backend: HttpTestingController;
  let meCalls: number;

  beforeEach(() => {
    provider = new FakeAuthProvider();
    meCalls = 0;
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        { provide: AuthProvider, useValue: provider },
        provideHttpClient(withInterceptors([problemDetailsInterceptor])),
        provideHttpClientTesting(),
        // A full reload cannot run in a test: navigate to the root URL instead.
        {
          provide: APP_RELOAD,
          useFactory: () => {
            const router = TestBed.inject(Router);
            return () => void router.navigateByUrl('/');
          },
        },
      ],
    });
    backend = TestBed.inject(HttpTestingController);
  });

  const signIn = () => (provider.stored = { accessToken: 't', expiresAt: '2999-01-01T00:00:00Z' });

  /** Navigates and answers every `/me` the guard asks for while the navigation runs. */
  async function navigate(
    harness: RouterTestingHarness,
    url: string,
    answer: (request: TestRequest) => void = provisioned,
  ): Promise<void> {
    let settled = false;
    const navigation = harness.navigateByUrl(url).finally(() => (settled = true));
    await vi.waitFor(() => {
      for (const request of backend.match(ME)) {
        meCalls++;
        answer(request);
      }
      if (!settled) {
        throw new Error('The navigation is still running.');
      }
    });
    await navigation;
  }

  const heading = (harness: RouterTestingHarness) =>
    harness.routeNativeElement?.querySelector('h2')?.textContent;

  /** Records whether the history page was ever attached, even for a moment. */
  function watchForHistory(harness: RouterTestingHarness): () => boolean {
    let seen = false;
    const root = harness.fixture.nativeElement as HTMLElement;
    const observer = new MutationObserver(() => {
      seen ||= root.querySelector('app-submissions-page') !== null;
    });
    observer.observe(root, { childList: true, subtree: true });
    return () => {
      observer.disconnect();
      return seen || root.querySelector('app-submissions-page') !== null;
    };
  }

  it('redirects to /login when signed out', async () => {
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/');

    expect(TestBed.inject(Router).url).toBe('/login');
    expect(heading(harness)).toContain('Sign in (development)');
    expect(meCalls).toBe(0);
  });

  it('renders the submissions page at the root URL when signed in', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/');

    expect(heading(harness)).toContain('Upload a portfolio');
  });

  it('sends a user without an organization to /onboarding without ever rendering the history page', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();
    const historyWasAttached = watchForHistory(harness);

    await navigate(harness, '/', notProvisioned);

    expect(TestBed.inject(Router).url).toBe('/onboarding');
    expect(heading(harness)).toContain('Set up your organization');
    expect(historyWasAttached()).toBe(false);
  });

  it('sends a user without an organization on a deep link to /onboarding', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/submissions/s-1', notProvisioned);

    expect(TestBed.inject(Router).url).toBe('/onboarding');
  });

  it('lets the page render when /me fails for another reason', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/', (request) =>
      request.flush(null, { status: 500, statusText: 'Server Error' }),
    );

    expect(TestBed.inject(Router).url).toBe('/');
  });

  it('asks /me once per session, not once per navigation', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/');
    await navigate(harness, '/submissions/s-1');
    await navigate(harness, '/');

    expect(meCalls).toBe(1);
  });

  it('asks /me again after a sign-out and a new sign-in in the same tab', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();
    await navigate(harness, '/');

    TestBed.inject(AuthService).signOut();
    await vi.waitFor(() => expect(TestBed.inject(Router).url).toBe('/login'));
    await TestBed.inject(AuthService).signIn('bob');
    await navigate(harness, '/');

    expect(meCalls).toBe(2);
  });

  it('shows the history page after onboarding, with exactly one new /me', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();
    await navigate(harness, '/', notProvisioned);
    const element = harness.routeNativeElement!;
    const input = element.querySelector('input')!;
    input.value = 'Acme Pension Fund';
    input.dispatchEvent(new Event('input'));

    element.querySelector('form')!.dispatchEvent(new Event('submit'));
    backend
      .expectOne('/api/v1/tenancy/onboarding')
      .flush(
        { tenantId: 't-1', tenantName: 'Acme Pension Fund' },
        { status: 201, statusText: 'Created' },
      );
    await vi.waitFor(() => {
      const requests = backend.match(ME);
      meCalls += requests.length;
      requests.forEach(provisioned);
      expect(TestBed.inject(Router).url).toBe('/');
      harness.detectChanges();
      expect(harness.routeNativeElement?.querySelector('#history-title')?.textContent).toBe(
        'Submission history',
      );
    });

    expect(meCalls).toBe(2);
  });

  it('never renders /login for a signed-in session: it shows the submissions page', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/login');

    expect(TestBed.inject(Router).url).toBe('/');
    expect(heading(harness)).toContain('Upload a portfolio');
  });

  it('sends a signed-in session on /login to its returnUrl', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/login?returnUrl=%2Fsubmissions%2Fs-1');

    expect(TestBed.inject(Router).url).toBe('/submissions/s-1');
  });

  it('renders the submission detail page when signed in', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/submissions/s-1');

    expect(heading(harness)).toContain('Submission');
  });

  it('redirects /submissions/:id to /login when signed out', async () => {
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/submissions/s-1');

    expect(TestBed.inject(Router).url).toBe('/login?returnUrl=%2Fsubmissions%2Fs-1');
  });

  it('redirects an unknown URL to the root URL when signed in', async () => {
    signIn();
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/does-not-exist');

    expect(TestBed.inject(Router).url).toBe('/');
  });

  it('sends an unknown URL to /login when signed out', async () => {
    const harness = await RouterTestingHarness.create();

    await navigate(harness, '/does-not-exist');

    expect(TestBed.inject(Router).url).toBe('/login');
  });
});
