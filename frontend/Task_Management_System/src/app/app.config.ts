import { ApplicationConfig } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { provideEffects } from '@ngrx/effects';
import { provideStore } from '@ngrx/store';

import { routes } from './app.routes';
import { authInterceptor } from './core/interceptors/auth.interceptor';
import { AuthEffects, authReducer } from './store/auth.store';
import { notificationsReducer } from './store/notification.store';
import { TaskEffects, taskReducer } from './store/task.store';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    provideStore({ auth: authReducer, tasks: taskReducer, notifications: notificationsReducer }),
    provideEffects(AuthEffects, TaskEffects)
  ]
};
