import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { appConfig } from './app.config';

describe('routes', () => {
  async function open(url: string, role?: string): Promise<string> {
    localStorage.clear();
    if (role) localStorage.setItem('auth', JSON.stringify({ accessToken: 'a', refreshToken: 'r', userId: 1, role }));
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    await RouterTestingHarness.create(url);
    return TestBed.inject(Router).url;
  }

  afterEach(() => localStorage.clear());

  it('sends a visitor to login', async () => expect(await open('/tasks')).toBe('/auth/login'));
  it('keeps a normal user out of admin', async () => expect(await open('/admin/users', 'User')).toBe('/dashboard'));
  it('skips login when signed in', async () => expect(await open('/auth/login', 'User')).toBe('/dashboard'));

  for (const url of ['/dashboard', '/tasks', '/tasks/new', '/tasks/5', '/tasks/5/edit', '/tasks/5/subtask/new',
    '/admin', '/admin/users', '/admin/audit']) {
    it(`opens ${url} for an admin`, async () => expect(await open(url, 'Admin')).toBe(url));
  }
});
