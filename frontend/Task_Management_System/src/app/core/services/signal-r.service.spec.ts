import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { AuthResponse, AuthService } from './auth.service';
import { SignalRService } from './signal-r.service';

describe('SignalRService', () => {
  const base = `${environment.apiUrl}/notifications`;
  const stored = (id: number, read: boolean) =>
    ({ id, type: 'Comment', message: `n${id}`, taskId: 1, timestamp: `2027-01-0${id}T10:00:00Z`, read });
  let service: SignalRService;
  let backend: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(SignalRService);
    backend = TestBed.inject(HttpTestingController);
    (service as any).loadStored();
    backend.expectOne(base).flush([stored(2, false), stored(1, true)]);
  });

  it('counts unread and saves each read once', () => {
    expect(service.unreadCount()).toBe(1);
    service.markRead('1');
    expect(service.unreadCount()).toBe(1);
    service.markRead('2');
    service.markRead('2');
    expect(service.unreadCount()).toBe(0);
    backend.expectOne(`${base}/2/read`).flush(null);
    backend.verify();
  });

  it('keeps live admin alerts when the stored list is loaded again, without doubles', () => {
    (service as any).receive({ ...stored(3, false), id: null });
    (service as any).receive(stored(2, false));
    expect(service.notifications().length).toBe(3);
    (service as any).loadStored();
    backend.expectOne(base).flush([stored(2, true)]);
    expect(service.notifications().map(n => n.message)).toEqual(['n3', 'n2']);
  });

  it('gets a new token for the connection when the old one has expired', async () => {
    const token = (exp: number) => `h.${btoa(JSON.stringify({ exp }))}.s`;
    const now = Date.now() / 1000;
    const session = { accessToken: token(now + 600), refreshToken: 'r' } as AuthResponse;
    const auth = TestBed.inject(AuthService);
    auth.iobjCurrentUser.set(session);
    expect(await auth.getValidAccessToken()).toBe(session.accessToken);

    const expired = { ...session, accessToken: token(now - 5) };
    localStorage.setItem('auth', JSON.stringify(expired));
    auth.iobjCurrentUser.set(expired);
    const result = auth.getValidAccessToken();
    backend.expectOne(`${environment.apiUrl}/auth/refresh`).flush(session);
    expect(await result).toBe(session.accessToken);
    localStorage.clear();
  });
});
