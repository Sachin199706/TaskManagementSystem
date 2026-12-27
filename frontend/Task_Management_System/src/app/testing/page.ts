import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { environment } from '../../environments/environment';
import { appConfig } from '../app.config';
import { SignalRService } from '../core/services/signal-r.service';
import { ToastService } from '../core/services/toast.service';

export const api = environment.apiUrl;

/** The body and status of a refused request, as the services send it. */
export const refused = (error: string, status = 400) =>
  [{ error, errors: [error] }, { status, statusText: 'Refused' }] as const;

/** Opens a page of the real app, for tests that use it like a person does. The API and live updates are stand-ins. */
export async function openPage(url: string, role: 'User' | 'Admin' | null = 'User') {
  localStorage.clear();
  if (role) {
    localStorage.setItem('auth', JSON.stringify(
      { accessToken: 'a', refreshToken: 'r', userId: 1, displayName: 'Asha Rao', role }));
  }
  TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
  const signalR = TestBed.inject(SignalRService);
  const connect = spyOn(signalR, 'connect').and.resolveTo();
  const harness = await RouterTestingHarness.create(url);
  const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
  const el = harness.routeNativeElement!;

  const find = <T extends HTMLElement = HTMLElement>(selector: string): T => {
    const found = el.querySelector<T>(selector);
    if (!found) throw new Error(`There is no ${selector} on the page`);
    return found;
  };
  return {
    harness, signalR, connect, navigate, el, find,
    backend: TestBed.inject(HttpTestingController),
    show: () => harness.detectChanges(),
    text: () => el.textContent!.replace(/\s+/g, ' '),
    toasts: () => TestBed.inject(ToastService).toasts().map(t => t.message),
    click(selector: string, label = '') {
      const target = Array.from(el.querySelectorAll<HTMLElement>(selector)).find(e => e.textContent!.includes(label));
      if (!target) throw new Error(`There is no ${selector} with "${label}" on the page`);
      target.click();
      harness.detectChanges();
    },
    fill(selector: string, value: string) {
      const field = find<HTMLInputElement>(selector);
      field.value = value;
      field.dispatchEvent(new Event(field.tagName === 'SELECT' ? 'change' : 'input'));
      harness.detectChanges();
    }
  };
}

export type Page = Awaited<ReturnType<typeof openPage>>;
