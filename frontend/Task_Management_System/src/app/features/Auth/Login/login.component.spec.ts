import { AuthService } from '../../../core/services/auth.service';
import { TestBed } from '@angular/core/testing';
import { api, openPage, Page, refused } from '../../../testing/page';

describe('login page', () => {
  let page: Page;
  beforeEach(async () => page = await openPage('/auth/login', null));
  afterEach(() => localStorage.clear());

  const signIn = () => {
    page.fill('[formControlName=username]', 'asha');
    page.fill('[formControlName=password]', 'Passw0rd-1');
    page.click('button[type=submit]');
    return page.backend.expectOne(`${api}/auth/login`);
  };

  it('asks for both fields and sends nothing without them', () => {
    page.click('button[type=submit]');
    expect(page.text()).toContain('Username is required');
    expect(page.text()).toContain('Password is required');
    page.backend.expectNone(`${api}/auth/login`);
  });

  it('signs in, starts live updates and opens the dashboard', () => {
    const request = signIn();
    expect(request.request.body).toEqual({ username: 'asha', password: 'Passw0rd-1' });
    request.flush({ accessToken: 'a', refreshToken: 'r', userId: 1, role: 'Admin' });

    const auth = TestBed.inject(AuthService);
    expect(auth.isLoggedIn()).toBeTrue();
    expect(auth.isAdmin()).toBeTrue();
    expect(page.connect).toHaveBeenCalled();
    expect(page.navigate).toHaveBeenCalledWith(['/dashboard']);
  });

  it('shows why sign-in was refused and lets the person try again', () => {
    signIn().flush(...refused('Wrong username or password.', 401));
    page.show();
    expect(page.find('.alert-error').textContent).toBe('Wrong username or password.');
    expect(page.find<HTMLButtonElement>('button[type=submit]').disabled).toBeFalse();
    expect(page.navigate).not.toHaveBeenCalledWith(['/dashboard']);
  });

  it('can show the password', () => {
    const type = () => page.find<HTMLInputElement>('[formControlName=password]').type;
    expect(type()).toBe('password');
    page.click('.toggle-pwd');
    expect(type()).toBe('text');
  });
});
