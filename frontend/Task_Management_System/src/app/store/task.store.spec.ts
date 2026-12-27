import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Store } from '@ngrx/store';
import { appConfig } from '../app.config';
import { environment } from '../../environments/environment';
import { selectSelectedTask, selectTasksLoading, TaskActions } from './task.store';

describe('task store', () => {
  const url = `${environment.apiUrl}/tasks/5`;
  const task: any = { id: 5, title: 'Old', priority: 'Low', status: 'Todo', dueDate: '2027-01-01', tags: [], subtasks: [] };
  let store: Store;
  let backend: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [...appConfig.providers, provideHttpClientTesting()] });
    store = TestBed.inject(Store);
    backend = TestBed.inject(HttpTestingController);
  });

  it('saves an edited task to the API', () => {
    let selected: any;
    store.select(selectSelectedTask).subscribe(t => selected = t);
    store.dispatch(TaskActions.loadTask({ id: 5 }));
    backend.expectOne(url).flush(task);

    store.dispatch(TaskActions.updateTask({ id: 5, req: { title: 'New' } }));
    const put = backend.expectOne({ url, method: 'PUT' });
    expect(put.request.body).toEqual({ title: 'New' });
    put.flush({ ...task, title: 'New' });
    expect(selected.title).toBe('New');
  });

  it('stops loading when a task cannot be opened', () => {
    let loading: boolean | undefined;
    store.select(selectTasksLoading).subscribe(l => loading = l);
    store.dispatch(TaskActions.loadTask({ id: 5 }));
    expect(loading).toBeTrue();
    backend.expectOne(url).flush(null, { status: 404, statusText: 'Not Found' });
    expect(loading).toBeFalse();
  });
});
