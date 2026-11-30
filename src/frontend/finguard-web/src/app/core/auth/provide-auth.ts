import { EnvironmentProviders, inject, Provider, provideAppInitializer } from '@angular/core';
import { RUNTIME_CONFIG, RuntimeConfig } from '../config/runtime-config';
import { AuthProvider } from './auth-provider';
import { DevAuthProvider } from './dev-auth-provider';

/**
 * The auth provider the runtime config selects (D-376), plus the initializer that lets it finish a sign-in redirect
 * before the first navigation. Entra's MSAL code is a separate chunk, fetched only in Entra mode.
 */
export async function provideAuth(
  config: RuntimeConfig,
): Promise<(Provider | EnvironmentProviders)[]> {
  const auth: Provider[] =
    config.auth.mode === 'entra'
      ? (await import('./entra-auth-provider')).provideEntraAuth(config.auth)
      : [{ provide: AuthProvider, useClass: DevAuthProvider }];
  return [
    { provide: RUNTIME_CONFIG, useValue: config },
    ...auth,
    provideAppInitializer(() => inject(AuthProvider).initialize()),
  ];
}
