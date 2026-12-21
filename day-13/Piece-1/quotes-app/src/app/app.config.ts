import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';

// No provideZoneChangeDetection / zone.js here: Angular 21 is zoneless by default,
// so signals alone tell Angular when to re-render.
export const appConfig: ApplicationConfig = {
  providers: [provideBrowserGlobalErrorListeners(), provideHttpClient()],
};
