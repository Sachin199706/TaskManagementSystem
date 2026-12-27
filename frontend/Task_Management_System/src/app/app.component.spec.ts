import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { AppComponent } from './app.component';
import { appConfig } from './app.config';
import { SignalRService } from './core/services/signal-r.service';
import { api } from './testing/page';

describe('AppComponent', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [...appConfig.providers, provideHttpClientTesting()],
    }).compileComponents();
  });

  it('should create the app', () => {
    const app = TestBed.createComponent(AppComponent).componentInstance;
    expect(app).toBeTruthy();
  });

  it('should build initials from the display name', () => {
    const app = TestBed.createComponent(AppComponent).componentInstance;
    expect(app.initials).toBe('U');
    app.auth.iobjCurrentUser.set({
      accessToken: '', refreshToken: '', userId: 1, username: 'asha',
      email: 'asha@example.com', displayName: 'Asha Rao', role: 'User'
    });
    expect(app.initials).toBe('AR');
  });

  it('shows the menu for the role, names the page, and signs out', async () => {
    localStorage.setItem('auth', JSON.stringify({ accessToken: 'a', refreshToken: 'r', displayName: 'Asha Rao', role: 'Admin' }));
    const signalR = TestBed.inject(SignalRService);
    const connect = spyOn(signalR, 'connect').and.resolveTo();
    const disconnect = spyOn(signalR, 'disconnect').and.resolveTo();
    const fixture = TestBed.createComponent(AppComponent);
    const el: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();
    expect(connect).toHaveBeenCalled();
    await TestBed.inject(Router).navigateByUrl('/admin/users');
    fixture.detectChanges();
    expect(el.querySelector('.page-title')!.textContent).toBe('User Management');
    expect(el.querySelector('.sidebar')!.textContent).toContain('Audit Log');

    fixture.componentInstance.auth.isAdmin.set(false);
    fixture.detectChanges();
    expect(el.querySelector('.sidebar')!.textContent).not.toContain('Audit Log');

    (el.querySelector('.user-chip') as HTMLElement).click();
    fixture.detectChanges();
    (el.querySelector('.user-menu-item') as HTMLElement).click();
    const request = TestBed.inject(HttpTestingController).expectOne(`${api}/auth/logout`);
    expect(request.request.body).toEqual({ refreshToken: 'r' });
    expect(disconnect).toHaveBeenCalled();
    expect(localStorage.getItem('auth')).toBeNull();
  });
});
