import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { environment } from '../../../environments/environment';
import { AuthService } from '../services/auth.service';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  const api = environment.apiUrl;
  const session = { accessToken: 'old', refreshToken: 'r1', userId: 1, role: 'User' };
  const unauthorized = { status: 401, statusText: 'Unauthorized' };
  let http: HttpClient;
  let backend: HttpTestingController;

  beforeEach(() => {
    localStorage.setItem('auth', JSON.stringify(session));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'auth/login', children: [] }]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting()
      ]
    });
    http = TestBed.inject(HttpClient);
    backend = TestBed.inject(HttpTestingController);
  });

  afterEach(() => { backend.verify(); localStorage.clear(); });

  it('adds the token to API calls only', () => {
    http.get(`${api}/users`).subscribe();
    http.get('https://example.com/x').subscribe();
    expect(backend.expectOne(`${api}/users`).request.headers.get('Authorization')).toBe('Bearer old');
    expect(backend.expectOne('https://example.com/x').request.headers.has('Authorization')).toBeFalse();
  });

  it('shares one refresh between calls that expire together', () => {
    const results: unknown[] = [];
    http.get(`${api}/a`).subscribe(r => results.push(r));
    http.get(`${api}/b`).subscribe(r => results.push(r));
    backend.expectOne(`${api}/a`).flush(null, unauthorized);
    backend.expectOne(`${api}/b`).flush(null, unauthorized);

    const refresh = backend.expectOne(`${api}/auth/refresh`);
    expect(refresh.request.body).toEqual({ refreshToken: 'r1' });
    refresh.flush({ ...session, accessToken: 'new', refreshToken: 'r2' });

    for (const path of ['a', 'b']) {
      const retry = backend.expectOne(`${api}/${path}`);
      expect(retry.request.headers.get('Authorization')).toBe('Bearer new');
      retry.flush(path);
    }
    expect(results).toEqual(['a', 'b']);
  });

  it('signs out when the refresh is rejected, but not on a server problem', () => {
    const auth = TestBed.inject(AuthService);
    const failRefresh = (status: number) => {
      http.get(`${api}/a`).subscribe({ error: () => {} });
      backend.expectOne(`${api}/a`).flush(null, unauthorized);
      backend.expectOne(`${api}/auth/refresh`).flush(null, { status, statusText: 'x' });
    };
    failRefresh(503);
    expect(auth.isLoggedIn()).toBeTrue();
    failRefresh(401);
    expect(auth.isLoggedIn()).toBeFalse();
  });
});
