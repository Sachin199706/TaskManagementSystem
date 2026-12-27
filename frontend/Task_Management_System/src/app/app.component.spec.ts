import { TestBed } from '@angular/core/testing';
import { AppComponent } from './app.component';
import { appConfig } from './app.config';

describe('AppComponent', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: appConfig.providers,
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
});
