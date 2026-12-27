import { CommonModule } from '@angular/common';
import { Component, inject, OnDestroy, OnInit } from '@angular/core';
import { RouterModule } from '@angular/router';
import { catchError, of, Subject, switchMap, takeUntil, timer } from 'rxjs';
import { AdminService } from '../../../core/services/admin.service';
import { SignalRService } from '../../../core/services/signal-r.service';
import { AdminMetrics, ChangeLog, HealthItem, PagedResult } from '../../../core/services/task.service';

@Component({
  selector: 'app-admin-dashboard',
  standalone: true,
  imports: [CommonModule, RouterModule],
  templateUrl: './admin-dashboard.component.html',
  styleUrl: './admin-dashboard.component.css'
})
export class AdminDashboardComponent implements OnInit, OnDestroy {
  private adminSvc = inject(AdminService);
  signalR = inject(SignalRService);

  metrics: AdminMetrics | null = null;
  auditLogs: PagedResult<ChangeLog> | null = null;

  /** Null until the first answer. */
  health: HealthItem[] | null = null;
  private destroy$ = new Subject<void>();

  ngOnInit(): void {
    this.adminSvc.getMetrics().subscribe(m => this.metrics = m);
    this.adminSvc.getAuditLogs(1, 10).subscribe(l => this.auditLogs = l);

    // The Task service runs the checks, so when it does not answer, it is the one that is down
    timer(0, 30_000).pipe(
      switchMap(() => this.adminSvc.getHealth().pipe(
        catchError(() => of([{ name: 'Task service', healthy: false }]))
      )),
      takeUntil(this.destroy$)
    ).subscribe(items => this.health = items);
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  healthIcon(name: string): string {
    const icons: Record<string, string> = { 'RabbitMQ': '🐇', 'Redis': '⚡', 'Elasticsearch': '🔍', 'SQL Server': '🗄️', 'Notification service': '🔔', 'User service': '👤' };
    return icons[name] ?? '⚙️';
  }

  pct(val: number, total: number): number {
    return total ? Math.round((val / total) * 100) : 0;
  }

  getNotifIcon(type: string): string {
    const icons: Record<string, string> = {
      'TaskCreated': '📝', 'StatusChanged': '🔄', 'Assigned': '👤',
      'Comment': '💬', 'AdminAlert': '🔔'
    };
    return icons[type] ?? '📌';
  }
}
