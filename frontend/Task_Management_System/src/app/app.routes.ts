import { Routes } from '@angular/router';
import { adminGuard, authGuard, guestGuard } from './core/guards/auth.guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'auth',
    canActivate: [guestGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'login' },
      {
        path: 'login',
        loadComponent: () => import('./features/Auth/Login/login.component').then(m => m.LoginComponent)
      },
      {
        path: 'register',
        loadComponent: () => import('./features/Auth/register.component').then(m => m.RegisterComponent)
      }
    ]
  },
  {
    path: 'dashboard',
    canActivate: [authGuard],
    loadComponent: () => import('./features/dashborad/dashborad.component').then(m => m.DashboradComponent)
  },
  {
    path: 'tasks',
    canActivate: [authGuard],
    children: [
      {
        path: '',
        loadComponent: () => import('./features/task-list/task-list.component').then(m => m.TaskListComponent)
      },
      {
        path: 'new',
        loadComponent: () => import('./features/task-form/task-form.component').then(m => m.TaskFormComponent)
      },
      {
        path: ':id',
        loadComponent: () => import('./features/task-detail/task-detail.component').then(m => m.TaskDetailComponent)
      },
      {
        path: ':id/edit',
        loadComponent: () => import('./features/task-form/task-form.component').then(m => m.TaskFormComponent)
      },
      {
        path: ':parentId/subtask/new',
        loadComponent: () => import('./features/task-form/task-form.component').then(m => m.TaskFormComponent)
      }
    ]
  },
  {
    path: 'admin',
    canActivate: [authGuard, adminGuard],
    children: [
      {
        path: '',
        loadComponent: () => import('./features/Admin/AdminDashboard/admin-dashboard.component')
          .then(m => m.AdminDashboardComponent)
      },
      {
        path: 'users',
        loadComponent: () => import('./features/Admin/User/admin-users.component').then(m => m.AdminUsersComponent)
      },
      {
        path: 'audit',
        loadComponent: () => import('./features/Admin/AuditLog/audit-log.component').then(m => m.AuditLogComponent)
      }
    ]
  },
  { path: '**', redirectTo: 'dashboard' }
];
