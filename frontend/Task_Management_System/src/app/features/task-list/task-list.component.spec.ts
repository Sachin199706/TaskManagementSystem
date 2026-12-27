import { api, openPage, Page } from '../../testing/page';

describe('task list', () => {
  const task = (id: number, title: string, status = 'Todo') =>
    ({ id, title, status, priority: 'High', dueDate: '2099-01-31', hasSubtasks: false, subtaskCount: 0 });
  let page: Page;

  const nextSearch = () => page.backend.expectOne(r => r.url === `${api}/tasks/search`);
  const answer = (total = 45, pageNumber = 1) => {
    const request = nextSearch();
    request.flush({ items: [task(1, 'Fix login'), task(2, 'Write docs', 'Review')], total, page: pageNumber, pageSize: 20 });
    page.show();
    return request.request.params;
  };

  beforeEach(async () => page = await openPage('/tasks'));
  afterEach(() => localStorage.clear());

  it('shows the tasks, urgent ones first', () => {
    const params = answer();
    expect(params.get('sortBy')).toBe('priority');
    expect(params.get('sortDirection')).toBe('desc');
    expect(params.has('status')).toBeFalse();
    expect(Array.from(page.el.querySelectorAll('.task-title')).map(t => t.textContent)).toEqual(['Fix login', 'Write docs']);
  });

  it('says so when there are no tasks', () => {
    nextSearch().flush({ items: [], total: 0, page: 1, pageSize: 20 });
    page.show();
    expect(page.text()).toContain('No tasks found.');
  });

  it('filters and sorts', () => {
    answer();
    const [status, priority, sort] = Array.from(page.el.querySelectorAll('select'));
    for (const [select, value, name] of [[status, 'Review', 'status'], [priority, 'Low', 'priority'], [sort, 'title', 'sortBy']] as const) {
      select.value = value;
      select.dispatchEvent(new Event('change'));
      expect(answer().get(name)).toBe(value);
    }
    page.click('button', 'Desc');
    expect(answer().get('sortDirection')).toBe('asc');
  });

  it('searches once, after the typing stops', async () => {
    answer();
    page.fill('.search-input', 'log');
    await new Promise(resolve => setTimeout(resolve, 100));
    page.fill('.search-input', 'login');
    page.backend.expectNone(r => r.url === `${api}/tasks/search`);
    await new Promise(resolve => setTimeout(resolve, 450));
    expect(answer().get('titleContains')).toBe('login');
  });

  it('turns pages and stops at both ends', () => {
    answer();
    const button = (label: string) =>
      Array.from(page.el.querySelectorAll<HTMLButtonElement>('.pagination button')).find(b => b.textContent!.includes(label))!;
    expect(page.text()).toContain('Page 1 of 3');
    expect(button('Prev').disabled).toBeTrue();
    page.click('.pagination button', 'Next');
    expect(answer(45, 3).get('page')).toBe('2');
    expect(button('Next').disabled).toBeTrue();
    page.click('.pagination button', 'Prev');
    expect(answer().get('page')).toBe('2');
  });

  it('changes a status from the list', () => {
    answer();
    page.click('.btn-icon[title="Change Status"]');
    expect(Array.from(page.el.querySelectorAll('.btn-status')).map(b => b.textContent!.trim()))
      .toEqual(['→ In Progress', '→ Cancelled']);
    page.click('.btn-status', 'In Progress');
    expect(page.el.querySelector('.modal')).toBeNull();
    page.backend.expectOne(`${api}/tasks/1/status`).flush({ ...task(1, 'Fix login', 'InProgress') });
    page.show();
    expect(page.find('.status-badge').textContent).toContain('In Progress');
  });
});
