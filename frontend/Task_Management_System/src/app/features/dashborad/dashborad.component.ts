import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Component, inject, OnDestroy, OnInit } from '@angular/core';
import { AuthService } from '../../core/services/auth.service';
import { MyTaskSummary, TaskService, TaskSummary } from '../../core/services/task.service';
import { SignalRService } from '../../core/services/signal-r.service';
import { Observable, Subject, takeUntil } from 'rxjs';
import { Store } from '@ngrx/store';
import { isOverdue } from '../../core/date';
import { selectTasks, selectTasksLoading, TaskActions, TaskState } from '../../store/task.store';


@Component({
  selector: 'app-dashborad',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './dashborad.component.html',
  styleUrl: './dashborad.component.css'
})
export class DashboradComponent implements OnInit, OnDestroy {
  myTasks: TaskSummary[] = [];
  private destroy$: Subject<void> = new Subject<void>();
  private store: Store<TaskState> = inject(Store);
  private taskSvc = inject(TaskService);
  private signalR = inject(SignalRService);
  summary: MyTaskSummary | null = null;
  loading$: Observable<boolean> = this.store.select(selectTasksLoading);



  constructor(public auth: AuthService) {
  }

  ngOnInit(): void {
    this.load();

    // A notification usually means that one of these tasks changed
    this.signalR.received$.pipe(takeUntil(this.destroy$)).subscribe(() => this.load());

    // Properly unsubscribe on destroy
    this.store.select(selectTasks)
      .pipe(takeUntil(this.destroy$))
      .subscribe(tasks => this.myTasks = tasks);


  }

  private load(): void {
    this.store.dispatch(TaskActions.loadTasks({
      criteria: { mine: true, sortBy: 'createdDate', sortDirection: 'desc', pageSize: 6 }
    }));
    this.taskSvc.getMySummary().pipe(takeUntil(this.destroy$)).subscribe({
      next: s => this.summary = s,
      error: err => console.warn('The task counts could not be loaded', err)
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }



  get greeting(): string {
    const lnumHours: number = new Date().getHours();
    if (lnumHours < 12) return "morning";
    else if (lnumHours < 17) return "afternoon";
    return "evening";
  }

  formatStatus(s: string): string {
    return s.replace(/([A-Z])/g, ' $1').trim();
  }

  isOverdue = isOverdue;


}
