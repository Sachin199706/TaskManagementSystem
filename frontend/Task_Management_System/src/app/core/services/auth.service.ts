import { Injectable, signal } from '@angular/core';
import { environment } from '../../../environments/environment';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Router } from '@angular/router';
import { catchError, finalize, firstValueFrom, Observable, shareReplay, tap, throwError } from 'rxjs';

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  userId: number;
  username: string;
  email: string;
  displayName: string;
  role: string;
}

export interface LoginRequest { username: string; password: string; }
export interface RegisterRequest { username: string; email: string; displayName: string; password: string; }

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly baseUrl = `${environment.apiUrl}/auth`;
  // Reactive state using Angular signals
  isAdmin = signal<boolean>(this.loadFromStorage()?.role === 'Admin');
  isLoggedIn = signal<boolean>(!!this.loadFromStorage());
  iobjCurrentUser = signal<AuthResponse|null>(this.loadFromStorage());
  private refreshInFlight: Observable<AuthResponse> | null = null;
  constructor(private http:HttpClient,private router:Router) { }

//#region Public Methods
  login(aobjLogin:LoginRequest):Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/login`, aobjLogin).pipe(
      tap(res=>this.setSession(res)),
      catchError(err=>throwError(()=>err))
    );
  }

  register(aobjRegister:RegisterRequest):Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/register`, aobjRegister).pipe(
      tap(res=>this.setSession(res)),
      catchError(err=>throwError(()=>err))
    );
  }

  /** A refresh token works only once, so calls that fail together share one refresh. */
  refreshToken():Observable<AuthResponse> {
    if (this.refreshInFlight) return this.refreshInFlight;

    // Read from storage because another tab may have refreshed the session already
    const lobjCurrentUser: AuthResponse | null = this.loadFromStorage();
    if (!lobjCurrentUser) {
      this.endSession();
      return throwError(() => new Error("not Logged in"));
    }

    this.refreshInFlight = this.http.post<AuthResponse>(`${this.baseUrl}/refresh`, {
      refreshToken: lobjCurrentUser.refreshToken
    }).pipe(
      tap(res=>this.setSession(res)),
      catchError((err: HttpErrorResponse) => {
        // Only a rejected token ends the session, not a network or server problem
        if (err.status === 400 || err.status === 401) this.endSession();
        return throwError(() => err);
      }),
      finalize(() => this.refreshInFlight = null),
      shareReplay(1)
    );
    return this.refreshInFlight;
  }

  logOut(): void{
    const refreshToken = this.loadFromStorage()?.refreshToken;
    // Sign out here even when the server cannot be reached
    this.http.post(`${this.baseUrl}/logout`, { refreshToken }).subscribe({ error: () => {} });
    this.endSession();
  }
  
  getAccessToken(): string|null{
    return this.iobjCurrentUser()?.accessToken ?? null;
  }

  /** For SignalR, which does not go through the interceptor. Refreshes a token that is about to expire. */
  async getValidAccessToken(): Promise<string> {
    const token = this.getAccessToken();
    if (!token) return '';
    try {
      const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
      if (JSON.parse(atob(payload)).exp * 1000 > Date.now() + 30_000) return token;
    } catch {
      // Not a readable token, so get a new one
    }
    return (await firstValueFrom(this.refreshToken())).accessToken;
  }

//#endregion

//#region Private Methods

private setSession(aobjAuthResponse: AuthResponse): void { 
    localStorage.setItem('auth', JSON.stringify(aobjAuthResponse));
    this.isLoggedIn.set(true);
    this.iobjCurrentUser.set(aobjAuthResponse);
    this.isAdmin.set(aobjAuthResponse.role === 'Admin');
}  

private loadFromStorage(): AuthResponse | null {
  const userData = localStorage.getItem('auth');
  return userData ? JSON.parse(userData) : null;
  }
  
private endSession(): void {
  this.clearSession();
  this.router.navigate(['/auth/login']);
}

private clearSession() {
  localStorage.removeItem('auth');
  this.iobjCurrentUser.set(null);
  this.isLoggedIn.set(false);
  this.isAdmin.set(false);
}  

  //#endregion
}
