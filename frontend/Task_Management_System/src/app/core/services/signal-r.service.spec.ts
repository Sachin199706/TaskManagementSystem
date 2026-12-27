import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import * as signalR from '@microsoft/signalr';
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

  describe('live connection', () => {
    let hub: any;
    let on: Record<string, (value?: any) => void>;

    beforeEach(() => {
      on = {};
      hub = {
        state: signalR.HubConnectionState.Connected,
        on: (name: string, handler: () => void) => on[name] = handler,
        onreconnecting: (handler: () => void) => on['reconnecting'] = handler,
        onreconnected: (handler: () => void) => on['reconnected'] = handler,
        onclose: (handler: () => void) => on['close'] = handler,
        start: jasmine.createSpy('start').and.resolveTo(),
        stop: jasmine.createSpy('stop').and.resolveTo(),
        invoke: jasmine.createSpy('invoke').and.resolveTo()
      };
      spyOn(signalR.HubConnectionBuilder.prototype, 'build').and.returnValue(hub);
    });

    it('passes on what the server sends', async () => {
      await service.connect();
      backend.expectOne(base).flush([]);
      expect(service.connectionState()).toBe('Connected');

      const received: string[] = [];
      const changed: number[] = [];
      service.received$.subscribe(n => received.push(n.message));
      service.taskChanged$.subscribe(id => changed.push(id));
      on['Notification'](stored(3, false));
      on['TaskChanged'](7);
      expect(received).toEqual(['n3']);
      expect(changed).toEqual([7]);
      expect(service.unreadCount()).toBe(1);
    });

    it('joins the open task again after the connection was lost', async () => {
      await service.connect();
      service.joinTaskGroup(7);
      on['reconnecting']();
      expect(service.connectionState()).toBe('Reconnecting');
      hub.invoke.calls.reset();
      on['reconnected']();
      expect(hub.invoke).toHaveBeenCalledOnceWith('JoinTaskGroup', 7);

      service.leaveTaskGroup(7);
      expect(hub.invoke).toHaveBeenCalledWith('LeaveTaskGroup', 7);
      hub.invoke.calls.reset();
      on['reconnected']();
      expect(hub.invoke).not.toHaveBeenCalled();
    });

    it('still loads the stored notifications when it cannot connect', async () => {
      spyOn(console, 'error');
      hub.start.and.rejectWith(new Error('down'));
      await service.connect();
      expect(service.connectionState()).toBe('Failed');
      backend.expectOne(base).flush([stored(2, false)]);
      expect(service.unreadCount()).toBe(1);
    });

    it('stops and empties the bell on sign-out', async () => {
      await service.connect();
      await service.disconnect();
      expect(hub.stop).toHaveBeenCalled();
      expect(service.notifications()).toEqual([]);
    });
  });
});
