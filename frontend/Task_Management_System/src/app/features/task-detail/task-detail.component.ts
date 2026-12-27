import { Component, inject, OnDestroy, OnInit } from '@angular/core';
import { Store } from '@ngrx/store';
import { isOverdue } from '../../core/date';
import { selectSelectedTask, selectTasksLoading, TaskActions } from '../../store/task.store';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterModule } from '@angular/router';
import { Actions, ofType } from '@ngrx/effects';
import { EMPTY, catchError, filter, Observable, Subject, switchMap, takeUntil } from 'rxjs';
import { TaskDetail, TaskService, Comment, ChangeLog } from '../../core/services/task.service';
import { AuthService } from '../../core/services/auth.service';
import { FormsModule } from '@angular/forms';
import { ToastService } from '../../core/services/toast.service';
import { SignalRService } from '../../core/services/signal-r.service';

@Component({
  selector: 'app-task-detail',
  standalone: true,
  imports: [CommonModule, RouterModule, FormsModule],
  templateUrl: './task-detail.component.html',
  styleUrl: './task-detail.component.css'
})
export class TaskDetailComponent implements OnInit, OnDestroy {
  private store: Store = inject(Store);
  private router: Router = inject(Router);
  private activatedRoute: ActivatedRoute = inject(ActivatedRoute);
  private taskSvc: TaskService = inject(TaskService);
  private signalR: SignalRService = inject(SignalRService);
  private actions$ = inject(Actions);
  private toast = inject(ToastService);
  private destroy$ = new Subject<void>();

  auth: AuthService = inject(AuthService);


  private taskId!: number;
  private stateTransitions: Record<string, string[]> = {
    'Todo': ['InProgress', 'Cancelled'],
    'InProgress': ['Review', 'Cancelled'],
    'Review': ['Completed', 'InProgress'],
    'Completed': ['InProgress'],
    'Cancelled': ['Todo']
  };
  history: ChangeLog[] = [];
  newComment = '';
  assigneeId: number | null = null;
  subscribed: boolean = false;
  comments: Comment[] = [];



  loading$: Observable<boolean> = this.store.select(selectTasksLoading);
  task$: Observable<TaskDetail | null> = this.store.select(selectSelectedTask);

  ngOnInit(): void {
    // Angular keeps this component when a subtask link changes only the id
    this.activatedRoute.paramMap.pipe(takeUntil(this.destroy$)).subscribe(params => {
      if (this.taskId) this.leaveGroup();
      this.openTask(+params.get('id')!);
    });

    this.task$.pipe(takeUntil(this.destroy$)).subscribe(t => this.subscribed = t?.isSubscribed ?? false);

    this.actions$.pipe(
      ofType(TaskActions.changeStatusSuccess, TaskActions.updateTaskSuccess), takeUntil(this.destroy$)
    ).subscribe(() => this.loadHistory());

    // Someone changed the open task. Update it in place, without the loading state.
    this.signalR.taskChanged$.pipe(
      filter(id => id === this.taskId),
      switchMap(id => this.taskSvc.getById(id).pipe(catchError(() => EMPTY))),
      filter(task => task.id === this.taskId),
      takeUntil(this.destroy$)
    ).subscribe(task => {
      this.store.dispatch(TaskActions.updateTaskSuccess({ task }));
      this.loadComments();
    });
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    this.leaveGroup();
  }

  private openTask(id: number): void {
    this.taskId = id;
    this.comments = [];
    this.history = [];
    this.newComment = '';
    this.assigneeId = null;
    this.store.dispatch(TaskActions.loadTask({ id }));
    this.loadComments();
    this.loadHistory();
    this.signalR.joinTaskGroup(id);
  }

  private leaveGroup(): void {
    this.signalR.leaveTaskGroup(this.taskId);

  }

  loadComments(): void {
    this.taskSvc.getComments(this.taskId).subscribe(c => this.comments = c);
  }

  loadHistory(): void {
    this.taskSvc.getHistory(this.taskId).subscribe(h => this.history = h);
  }



  changeStatus(id: number, newStatus: string): void {
    this.store.dispatch(TaskActions.changeStatus({ id, newStatus }));
  }

  getAvailableStatuses(astrCurrent: string): string[] {
    return this.stateTransitions[astrCurrent] ?? [];
  }

  formatStatus(s: string): string {
    return s.replace(/([A-Z])/g, ' $1').trim();
  }
  isOverdue = isOverdue;


  toggleSubscribe(): void {
    if (this.subscribed) {
      this.taskSvc.unsubscribe(this.taskId).subscribe({
        next: _ => {
          this.subscribed = false;
        }
      })
      return;
    }

    this.taskSvc.subscribe(this.taskId).subscribe({
      next: _ => {
        this.subscribed = true;
      }
    })

  }

  getChangeIcon(type: string): string {
    const icons: Record<string, string> = {
      'CREATED': 'fa-solid fa-sparkles',
      'UPDATED': 'fa-solid fa-pen-to-square',
      'STATUS_CHANGED': 'fa-solid fa-rotate',
      'ASSIGNED': 'fa-solid fa-user-check',
      'PRIORITY_CHANGED': 'fa-solid fa-triangle-exclamation'
    };

    return icons[type] ?? 'fa-solid fa-thumbtack';
  }

  assignTask(taskId: number): void {
    if (!this.assigneeId) return;
    this.taskSvc.assign(taskId, this.assigneeId).subscribe({
      next: task => {
        this.store.dispatch(TaskActions.updateTaskSuccess({ task }));
        this.assigneeId = null;
        this.toast.success('Task assigned.');
      },
      error: err => this.toast.error(err.error?.error || 'The task could not be assigned.')
    });
  }

  addComment(taskId: number): void {
    if (!this.newComment.trim()) return;
    this.taskSvc.addComment(taskId, this.newComment).subscribe({
      next: (c: Comment) => {
        this.comments = [c, ...this.comments];
        this.newComment = '';
      },
      error: err => this.toast.error(err.error?.error || 'The comment could not be posted.')
    });
  }
  deleteTask(id: number): void {
    if (confirm('Delete this task permanently?')) {
      this.store.dispatch(TaskActions.deleteTask({ id }));
      this.router.navigate(['/tasks']);

    }
  }
}
