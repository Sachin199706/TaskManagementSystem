import { api, openPage } from '../../testing/page';

describe('dashboard', () => {
  it('shows my numbers and tasks, and loads them again when a notification arrives', async () => {
    const page = await openPage('/dashboard');
    const answer = (total: number, title: string) => {
      const search = page.backend.expectOne(r => r.url === `${api}/tasks/search`);
      expect(search.request.params.get('mine')).toBe('true');
      search.flush({ items: [{ id: 5, title, status: 'InProgress', priority: 'High', dueDate: '2020-01-01' }], total, page: 1, pageSize: 6 });
      page.backend.expectOne(r => r.url === `${api}/tasks/my-summary`).flush({ total, inProgress: 1, inReview: 0, overdue: 1 });
      page.show();
    };
    expect(page.find('.stat-num').textContent).toBe('–');
    answer(4, 'Fix login');
    expect(page.text()).toMatch(/Good (morning|afternoon|evening), Asha Rao/);
    expect(page.find('.stat-num').textContent).toBe('4');
    expect(page.find('.recent-item').textContent).toContain('In Progress');

    page.signalR.received$.next({ id: '1', type: 'Assigned', message: '', timestamp: new Date(), read: false });
    answer(5, 'Write docs');
    expect(page.find('.stat-num').textContent).toBe('5');
    expect(page.find('.ri-title').textContent).toBe('Write docs');
    localStorage.clear();
  });
});
