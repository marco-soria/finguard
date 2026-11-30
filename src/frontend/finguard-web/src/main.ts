import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { provideAuth } from './app/core/auth/provide-auth';
import { loadRuntimeConfig } from './app/core/config/runtime-config';
import { renderStartupError } from './app/core/config/startup-error';

// The runtime config picks the auth mode before bootstrap (D-376): one build for every environment.
loadRuntimeConfig()
  .then(async (config) =>
    bootstrapApplication(App, {
      ...appConfig,
      providers: [...appConfig.providers, ...(await provideAuth(config))],
    }),
  )
  .catch((err: unknown) => {
    console.error(err);
    renderStartupError(document, err);
  });
