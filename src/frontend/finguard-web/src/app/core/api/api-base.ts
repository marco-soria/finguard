import { inject, InjectionToken } from '@angular/core';
import { RUNTIME_CONFIG } from '../config/runtime-config';

/** The Api origin from the runtime config (D-394); empty in dev, where `/api/` goes through the proxy. */
export function injectApiOrigin(): string {
  return inject(RUNTIME_CONFIG, { optional: true })?.apiBaseUrl ?? '';
}

/** Every API call goes under this version prefix (D-302), after the Api origin. The interceptor matches it. */
export const API_BASE = new InjectionToken<string>('API_BASE', {
  providedIn: 'root',
  factory: () => `${injectApiOrigin()}/api/v1`,
});
