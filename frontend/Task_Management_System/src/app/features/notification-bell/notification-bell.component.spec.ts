import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { appConfig } from '../../app.config';
import { INotification, SignalRService } from '../../core/services/signal-r.service';
import { api } from '../../testing/page';
import { NotificationBellComponent } from './notification-bell.component';

describe('notification bell', () => {
  const minutesAgo = (minutes: number) => new Date(Date.now() - minutes * 60_000);
  const items: INotification[] = [
    { id: '3', type: 'Comment', message: 'New comment', taskId: 7, timestamp: minutesAgo(0), read: false },
    { id: '2', type: 'Deleted', message: 'Task deleted', timestamp: minutesAgo(125), read: false },
    { id: '1', type: 'Other', message: 'Old news', taskId: 8, timestamp: minutesAgo(60 * 24 * 3), read: true },
  ];
  let fixture: ComponentFixture<NotificationBellComponent>;
  let el: HTMLElement;
  let backend: HttpTestingController;
  let signalR: SignalRService;
  let navigate: jasmine.Spy;

  const click = (target: Element) => { (target as HTMLElement).click(); fixture.detectChanges(); };
  const button = (label: string) => Array.from(el.querySelectorAll('button')).find(b => b.textContent!.includes(label))!;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    signalR = TestBed.inject(SignalRService);
    signalR.notifications.set(items);
    backend = TestBed.inject(HttpTestingController);
    navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);
    fixture = TestBed.createComponent(NotificationBellComponent);
    el = fixture.nativeElement;
    document.body.appendChild(el);
    fixture.detectChanges();
  });

  it('counts the unread ones and lists them all with their age', () => {
    expect(el.querySelector('.badge')!.textContent).toBe('2');
    expect(el.querySelector('.dropdown')).toBeNull();
    click(el.querySelector('.bell-btn')!);
    expect(Array.from(el.querySelectorAll('.notif-time')).map(t => t.textContent)).toEqual(['just now', '2h ago', '3d ago']);
    expect(el.querySelectorAll('.unread').length).toBe(2);

    signalR.notifications.set(Array.from({ length: 100 }, (_, i) => ({ ...items[0], id: `${i}` })));
    fixture.detectChanges();
    expect(el.querySelector('.badge')!.textContent).toBe('99+');
  });

  it('opens the task, marks it read and closes', () => {
    click(el.querySelector('.bell-btn')!);
    click(el.querySelector('.notif-item')!);
    backend.expectOne(`${api}/notifications/3/read`).flush(null);
    expect(navigate).toHaveBeenCalledOnceWith(['/tasks', 7]);
    expect(el.querySelector('.dropdown')).toBeNull();
    expect(el.querySelector('.badge')!.textContent).toBe('1');
  });

  it('stays on the page for a deleted task', () => {
    click(el.querySelector('.bell-btn')!);
    click(el.querySelectorAll('.notif-item')[1]);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('marks all as read and clears', () => {
    click(el.querySelector('.bell-btn')!);
    click(button('Mark all read'));
    backend.expectOne({ url: `${api}/notifications/read`, method: 'PUT' }).flush(null);
    expect(el.querySelector('.badge')).toBeNull();
    click(button('Clear'));
    backend.expectOne({ url: `${api}/notifications`, method: 'DELETE' }).flush(null);
    expect(el.textContent).toContain('No notifications yet');
  });

  it('closes on a click somewhere else', () => {
    click(el.querySelector('.bell-btn')!);
    click(el.querySelector('.dropdown-header')!);
    expect(el.querySelector('.dropdown')).not.toBeNull();
    click(document.body);
    expect(el.querySelector('.dropdown')).toBeNull();
  });
});
