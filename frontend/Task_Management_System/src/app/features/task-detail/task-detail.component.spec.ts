import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { api, openPage, Page, refused } from '../../testing/page';

describe('task page', () => {
  const url = `${api}/tasks/5`;
  const task = {
    id: 5, title: 'Fix login', description: '', dueDate: '2099-01-31', priority: 'High', status: 'Todo', creatorId: 1,
    createdAt: '2027-01-01T10:00:00Z', updatedAt: '2027-01-01T10:00:00Z', tags: ['bug'], isSubscribed: false,
    subtasks: [{ id: 6, title: 'Write a test', priority: 'Low', status: 'InProgress', dueDate: '2099-01-31' }]
  };
  const comment = (id: number, content: string) =>
    ({ id, taskId: 5, userId: 2, content, createdAt: '2027-01-01T10:00:00Z' });
  const created = { id: 1, taskId: 5, userId: 1, changeType: 'CREATED', timestamp: '2027-01-01T10:00:00Z' };
  let page: Page;

  async function open(role: 'User' | 'Admin' = 'User') {
    page = await openPage('/tasks/5', role);
    page.backend.expectOne(url).flush(task);
    page.backend.expectOne(`${url}/comments`).flush([comment(1, 'First')]);
    page.backend.expectOne(`${url}/history`).flush([created]);
    page.show();
  }
  const comments = () => Array.from(page.el.querySelectorAll('.comment-body')).map(c => c.textContent);

  afterEach(() => localStorage.clear());

  it('shows the task with its subtasks, comments and history', async () => {
    await open();
    for (const part of ['Fix login', 'No description provided.', 'bug', 'Write a test', 'First', 'CREATED']) {
      expect(page.text()).toContain(part);
    }
    expect(page.text()).not.toContain('Delete');
  });

  it('offers only the allowed steps, and shows the new status with fresh history', async () => {
    await open();
    const steps = () => Array.from(page.el.querySelectorAll('.btn-transition')).map(b => b.textContent!.trim());
    expect(steps()).toEqual(['→ In Progress', '→ Cancelled']);

    page.click('.btn-transition', 'In Progress');
    const request = page.backend.expectOne({ url: `${url}/status`, method: 'PATCH' });
    expect(request.request.body).toEqual({ newStatus: 'InProgress' });
    request.flush({ ...task, status: 'InProgress' });
    page.backend.expectOne(`${url}/history`).flush(
      [{ ...created, id: 2, changeType: 'STATUS_CHANGED', oldValue: 'Todo', newValue: 'InProgress' }]);
    page.show();
    expect(page.find('.status-chip').textContent).toContain('In Progress');
    expect(steps()).toEqual(['→ Review', '→ Cancelled']);
    expect(page.text()).toContain('STATUS_CHANGED');
  });

  it('posts a comment, and keeps the text when it is refused', async () => {
    await open();
    const post = () => page.click('button', 'Post');
    page.fill('.comment-input', '  ');
    expect(page.el.querySelector<HTMLButtonElement>('.comment-form button')!.disabled).toBeTrue();

    page.fill('.comment-input', 'Second');
    post();
    page.backend.expectOne({ url: `${url}/comments`, method: 'POST' }).flush(...refused('The comment is too long.'));
    expect(page.toasts()).toEqual(['The comment is too long.']);

    post();
    const request = page.backend.expectOne({ url: `${url}/comments`, method: 'POST' });
    expect(request.request.body).toEqual({ content: 'Second' });
    request.flush(comment(2, 'Second'));
    page.show();
    expect(comments()).toEqual(['Second', 'First']);
    page.backend.expectNone(`${url}/comments`);
  });

  it('assigns the task, and shows why an unknown user is refused', async () => {
    await open();
    page.click('.assign-row button');
    page.backend.expectNone(`${url}/assign`);

    page.fill('.assign-input', '50');
    page.click('.assign-row button');
    page.backend.expectOne(`${url}/assign`).flush(...refused('User 50 was not found.', 404));

    page.fill('.assign-input', '2');
    page.click('.assign-row button');
    const request = page.backend.expectOne(`${url}/assign`);
    expect(request.request.body).toEqual({ assigneeId: 2 });
    request.flush({ ...task, assigneeId: 2 });
    page.show();
    expect(page.toasts()).toEqual(['User 50 was not found.', 'Task assigned.']);
    expect(page.el.querySelector('.meta-row')!.textContent).toContain('#2');
  });

  it('subscribes and unsubscribes', async () => {
    await open();
    page.click('.title-actions button');
    page.backend.expectOne({ url: `${url}/subscribe`, method: 'POST' }).flush(null);
    page.show();
    page.click('.title-actions button');
    page.backend.expectOne({ url: `${url}/subscribe`, method: 'DELETE' }).flush(null);
    page.show();
    expect(page.find('.title-actions button i').className).toContain('fa-bell');
    expect(page.find('.title-actions button i').className).not.toContain('fa-bell-slash');
  });

  it('lets an admin delete the task, but only after a yes', async () => {
    await open('Admin');
    const confirm = spyOn(window, 'confirm').and.returnValue(false);
    page.click('.btn-danger');
    page.backend.expectNone({ url, method: 'DELETE' });

    confirm.and.returnValue(true);
    page.click('.btn-danger');
    page.backend.expectOne({ url, method: 'DELETE' }).flush(null);
    expect(page.navigate).toHaveBeenCalledWith(['/tasks']);
  });

  it('updates in place when somebody else changes this task', async () => {
    await open();
    page.signalR.taskChanged$.next(99);
    page.backend.expectNone(url);
    page.signalR.taskChanged$.next(5);
    page.backend.expectOne(url).flush({ ...task, title: 'Fix sign-in' });
    page.backend.expectOne(`${url}/comments`).flush([comment(2, 'Second'), comment(1, 'First')]);
    page.show();
    expect(page.text()).toContain('Fix sign-in');
    expect(comments()).toEqual(['Second', 'First']);
  });

  it('follows the open task for live updates, also when a subtask is opened', async () => {
    await open();
    const join = spyOn(page.signalR, 'joinTaskGroup');
    const leave = spyOn(page.signalR, 'leaveTaskGroup');
    await TestBed.inject(Router).navigateByUrl('/tasks/6');
    expect(leave).toHaveBeenCalledOnceWith(5);
    expect(join).toHaveBeenCalledOnceWith(6);
    page.backend.expectOne(`${api}/tasks/6`);
    await TestBed.inject(Router).navigateByUrl('/tasks/new');
    expect(leave).toHaveBeenCalledWith(6);
  });
});
