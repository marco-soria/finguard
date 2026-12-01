import swaConfig from '../../../../public/staticwebapp.config.json';

/** The headers and fallback Azure Static Web Apps serves (ADR-0019, D-396). CD replaces `__API_ORIGIN__`. */
describe('staticwebapp.config.json', () => {
  const headers: Record<string, string> = swaConfig.globalHeaders;
  const csp = headers['Content-Security-Policy'];
  const directives = new Map(
    csp.split(';').map((part) => {
      const [name, ...values] = part.trim().split(/\s+/);
      return [name, values] as const;
    }),
  );

  it.each([
    'Content-Security-Policy',
    'Strict-Transport-Security',
    'X-Content-Type-Options',
    'Referrer-Policy',
    'Permissions-Policy',
    'Cross-Origin-Opener-Policy',
  ])('sends %s', (name) => {
    expect(headers[name]).toBeTruthy();
  });

  it('never allows eval or inline scripts', () => {
    expect(csp).not.toContain('unsafe-eval');
    expect(directives.get('script-src')).toEqual(["'self'"]);
  });

  it('cannot be framed and limits connections to self, the Api and Entra', () => {
    expect(directives.get('frame-ancestors')).toEqual(["'none'"]);
    expect(directives.get('object-src')).toEqual(["'none'"]);
    expect(directives.get('connect-src')).toEqual([
      "'self'",
      '__API_ORIGIN__',
      'https://*.ciamlogin.com',
    ]);
    expect(directives.get('frame-src')).toEqual(['https://*.ciamlogin.com']);
  });

  it('sends HSTS for a year and nosniff', () => {
    expect(headers['Strict-Transport-Security']).toBe('max-age=31536000; includeSubDomains');
    expect(headers['X-Content-Type-Options']).toBe('nosniff');
  });

  it('turns off camera, microphone and geolocation', () => {
    for (const feature of ['camera=()', 'microphone=()', 'geolocation=()']) {
      expect(headers['Permissions-Policy']).toContain(feature);
    }
  });

  it('falls back to index.html for client routes but never for files', () => {
    expect(swaConfig.navigationFallback.rewrite).toBe('/index.html');
    expect(swaConfig.navigationFallback.exclude).toEqual([
      '/assets/*',
      '*.{js,css,png,svg,ico,json}',
    ]);
  });

  it('never caches the runtime config', () => {
    const route = swaConfig.routes.find((r) => r.route === '/runtime-config.json');
    expect(route?.headers['Cache-Control']).toBe('no-store');
  });
});
