import { HttpClient } from '@angular/common/http';
import { computed, Injectable, signal } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthService } from './auth.service';
import { ToastService } from './toast.service';

export interface INotification {
  id: string;
  type: string;
  message: string;
  taskId?: number;
  timestamp: Date;
  read: boolean;
}

/** As the API sends it. An admin alert has no id, because it is only shown live and not stored. */
type NotificationDto = Omit<INotification, 'id'> & { id: number | null };

const MAX_SHOWN = 50;

@Injectable({
  providedIn: 'root'
})
export class SignalRService {
  private readonly base = `${environment.apiUrl}/notifications`;
  private hub?: signalR.HubConnection;
  private openTaskId: number | null = null;

  notifications = signal<INotification[]>([]);
  unreadCount = computed(() => this.notifications().filter(n => !n.read).length);
  connectionState = signal<string>('Disconnected');

  /** Every notification that arrives live. */
  received$ = new Subject<INotification>();

  /** The id of a task that someone just changed, while its page is open. */
  taskChanged$ = new Subject<number>();

  constructor(private auth: AuthService, private http: HttpClient, private toast: ToastService) { }

  //#region Public Methods

  markAllRead(): void {
    this.notifications.update(ns => ns.map(n => ({ ...n, read: true })));
    this.http.put(`${this.base}/read`, {}).subscribe({ error: () => this.saveFailed() });
  }

  markRead(id: string): void {
    const notification = this.notifications().find(n => n.id === id);
    if (!notification || notification.read) return;
    this.notifications.update(ns => ns.map(n => n.id === id ? { ...n, read: true } : n));
    if (this.isStored(id)) {
      this.http.put(`${this.base}/${id}/read`, {}).subscribe({ error: () => this.saveFailed() });
    }
  }

  clearAll(): void {
    this.notifications.set([]);
    this.http.delete(this.base).subscribe({ error: () => this.saveFailed() });
  }

  //#endregion

  //#region Private Methods

  private toNotification(dto: NotificationDto): INotification {
    return { ...dto, id: dto.id === null ? `live-${crypto.randomUUID()}` : String(dto.id) };
  }

  private isStored(id: string): boolean {
    return !id.startsWith('live-');
  }

  private saveFailed(): void {
    this.toast.error('The notifications could not be updated.');
  }

  /** Gets what arrived while this person was away. Runs after each connect, so nothing is missed. */
  private loadStored(): void {
    this.http.get<NotificationDto[]>(this.base).subscribe({
      next: stored => this.notifications.update(current =>
        [...current.filter(n => !this.isStored(n.id)), ...stored.map(n => this.toNotification(n))]
          .sort((a, b) => new Date(b.timestamp).getTime() - new Date(a.timestamp).getTime())
          .slice(0, MAX_SHOWN)),
      error: err => console.warn('Notifications could not be loaded', err)
    });
  }

  private receive(dto: NotificationDto): void {
    const notification = this.toNotification(dto);
    if (this.notifications().some(n => n.id === notification.id)) return;
    this.notifications.update(ns => [notification, ...ns].slice(0, MAX_SHOWN));
    this.toast.info(notification.message);
    this.received$.next(notification);
  }

  private onConnected(): void {
    this.connectionState.set('Connected');
    this.loadStored();
    // The server forgets groups when the connection drops
    if (this.openTaskId !== null) this.send('JoinTaskGroup', this.openTaskId);
  }

  private send(method: string, taskId: number): void {
    if (this.hub?.state !== signalR.HubConnectionState.Connected) return;
    this.hub.invoke(method, taskId).catch(e => console.warn(`SignalR ${method} failed`, e));
  }

  //#endregion

  //#region SignalR Connection Methods

  async connect(): Promise<void> {
    await this.disconnect();

    const hub = new signalR.HubConnectionBuilder()
      .withUrl(`${environment.signalRUrl}/hubs/notifications`, {
        accessTokenFactory: () => this.auth.getValidAccessToken()
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();
    this.hub = hub;

    hub.onreconnecting(() => this.connectionState.set('Reconnecting'));
    hub.onreconnected(() => this.onConnected());
    hub.onclose(() => this.connectionState.set('Disconnected'));
    hub.on('Notification', (dto: NotificationDto) => this.receive(dto));
    hub.on('TaskChanged', (taskId: number) => this.taskChanged$.next(taskId));

    try {
      await hub.start();
      this.onConnected();
    } catch (err) {
      console.error('SignalR connection failed:', err);
      this.connectionState.set('Failed');
      this.loadStored();
    }
  }

  joinTaskGroup(taskId: number): void {
    this.openTaskId = taskId;
    this.send('JoinTaskGroup', taskId);
  }

  leaveTaskGroup(taskId: number): void {
    this.openTaskId = null;
    this.send('LeaveTaskGroup', taskId);
  }

  /** Also empties the bell, so the next person on this browser does not see it. */
  async disconnect(): Promise<void> {
    this.notifications.set([]);
    const hub = this.hub;
    this.hub = undefined;
    await hub?.stop();
  }

  //#endregion
}
