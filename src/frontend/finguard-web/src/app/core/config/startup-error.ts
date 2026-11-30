import { RuntimeConfigError } from './runtime-config';

/**
 * Replaces the page with a plain message when the app cannot start (D-376). Built with DOM APIs, no inline script or
 * HTML strings (CSP). Shows the configuration reason, which names keys only, never values; anything else stays generic.
 */
export function renderStartupError(doc: Document, error: unknown): void {
  const main = doc.createElement('main');
  main.setAttribute('role', 'alert');
  main.className = 'startup-error';

  const heading = doc.createElement('h1');
  heading.textContent = 'FinGuard cannot start';
  const message = doc.createElement('p');
  message.textContent =
    error instanceof RuntimeConfigError
      ? `${error.message} Check runtime-config.json (or runtime-config.local.json) and reload.`
      : 'An unexpected error stopped the app. Reload the page; if it keeps happening, try again later.';

  main.append(heading, message);
  doc.body.replaceChildren(main);
}
