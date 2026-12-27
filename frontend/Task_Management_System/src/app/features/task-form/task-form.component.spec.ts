import { fakeAsync, tick } from '@angular/core/testing';
import { api, openPage, Page, refused } from '../../testing/page';

describe('task form', () => {
  let page: Page;
  afterEach(() => localStorage.clear());

  const fillIn = () => {
    page.fill('[formControlName=title]', 'Fix login');
    page.fill('[formControlName=dueDate]', '2099-01-31');
    page.fill('[formControlName=description]', 'It fails');
    page.click('.priority-btn', 'High');
  };
  const addTag = (tag: string) => {
    page.fill('.tags-input-wrapper input', tag);
    page.find('.tags-input-wrapper input').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    page.show();
  };
  const sent = { title: 'Fix login', dueDate: '2099-01-31', description: 'It fails', priority: 'High' };

  it('needs a title and a due date', async () => {
    page = await openPage('/tasks/new');
    page.click('button[type=submit]');
    expect(page.text()).toContain('Title is required');
    expect(page.text()).toContain('Due date is required');
    page.backend.expectNone(`${api}/tasks`);
  });

  it('creates a task with its tags and opens the list', async () => {
    page = await openPage('/tasks/new');
    fillIn();
    for (const tag of ['bug', ' web ', 'bug', ' ', 'old']) addTag(tag);
    page.click('.tag:last-of-type button');

    page.click('button[type=submit]');
    const request = page.backend.expectOne({ url: `${api}/tasks`, method: 'POST' });
    expect(request.request.body).toEqual({ ...sent, tags: ['bug', 'web'] });
    request.flush({ id: 5, ...sent, tags: [], subtasks: [] });
    expect(page.navigate).toHaveBeenCalledWith(['/tasks']);
  });

  it('keeps what was typed when the task is refused', async () => {
    page = await openPage('/tasks/new');
    fillIn();
    page.click('button[type=submit]');
    page.backend.expectOne(`${api}/tasks`).flush(...refused('The title is too long.'));
    page.show();
    expect(page.find('.alert-error').textContent).toBe('The title is too long.');
    expect(page.find<HTMLInputElement>('[formControlName=title]').value).toBe('Fix login');
    expect(page.find<HTMLButtonElement>('button[type=submit]').disabled).toBeFalse();
    expect(page.navigate).not.toHaveBeenCalled();
  });

  it('loads a task, saves the edit and goes back to it', async () => {
    page = await openPage('/tasks/5/edit');
    page.backend.expectOne(`${api}/tasks/5`).flush({
      id: 5, title: 'Old', description: 'It fails', dueDate: '2099-01-31T00:00:00', priority: 'High', tags: ['bug']
    });
    page.show();
    expect(page.find<HTMLInputElement>('[formControlName=dueDate]').value).toBe('2099-01-31');
    page.fill('[formControlName=title]', 'Fix login');

    fakeAsync(() => {
      page.click('button[type=submit]');
      const request = page.backend.expectOne({ url: `${api}/tasks/5`, method: 'PUT' });
      expect(request.request.body).toEqual({ ...sent, tags: ['bug'] });
      request.flush({ id: 5, ...sent, tags: ['bug'], subtasks: [] });
      page.show();
      expect(page.text()).toContain('Task updated!');
      tick(1000);
    })();
    expect(page.navigate).toHaveBeenCalledWith(['/tasks', 5]);
  });

  it('adds a subtask to its parent, and shows why one is refused', async () => {
    page = await openPage('/tasks/5/subtask/new');
    expect(page.text()).toContain('Subtask of Task #5');
    fillIn();
    page.click('button[type=submit]');
    page.backend.expectOne(`${api}/tasks/5/subtasks`).flush(...refused('Task 5 was not found.', 404));
    page.show();
    expect(page.find('.alert-error').textContent).toBe('Task 5 was not found.');

    page.click('button[type=submit]');
    const request = page.backend.expectOne(`${api}/tasks/5/subtasks`);
    expect(request.request.body).toEqual({ ...sent, tags: [] });
    request.flush({ id: 6 });
    expect(page.navigate).toHaveBeenCalledWith(['/tasks', 6]);
  });
});
