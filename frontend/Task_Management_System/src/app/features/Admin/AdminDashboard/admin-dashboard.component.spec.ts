import { api, openPage, Page } from '../../../testing/page';

describe('admin dashboard', () => {
  let page: Page;
  beforeEach(async () => page = await openPage('/admin', 'Admin'));
  // Leaving the page stops its health checks, which would otherwise repeat
  afterEach(() => { page.harness.fixture.destroy(); localStorage.clear(); });

  it('shows the numbers, the latest changes and live activity', () => {
    page.backend.expectOne(`${api}/admin/metrics`).flush({
      totalTasks: 3, todoCount: 1, inProgressCount: 2, reviewCount: 0, completedCount: 0, cancelledCount: 0,
      overdueCount: 1, urgentCount: 0
    });
    page.backend.expectOne(r => r.url === `${api}/admin/audit-logs`).flush({
      items: [{ id: 1, taskId: 5, userId: 2, changeType: 'CREATED', timestamp: '2027-01-01T10:00:00Z' }], total: 1
    });
    page.signalR.notifications.set(
      [{ id: '1', type: 'AdminAlert', message: 'A task was created', taskId: 5, timestamp: new Date(), read: false }]);
    page.show();
    expect(page.find('.kpi-blue .kpi-value').textContent).toBe('3');
    expect(page.find('.bar-inprogress').style.width).toBe('67%');
    expect(page.find('.audit-table tbody').textContent).toContain('CREATED');
    expect(page.find('.notification-feed').textContent).toContain('A task was created');
  });

  it('shows which parts of the system work', async () => {
    const health = () => page.find('.health-grid').textContent!.replace(/\s+/g, ' ');
    expect(health()).toContain('Checking...');
    await new Promise(resolve => setTimeout(resolve)); // The first check starts from a timer
    page.backend.expectOne(`${api}/admin/health`).flush([{ name: 'Redis', healthy: false }, { name: 'RabbitMQ', healthy: true }]);
    page.show();
    expect(health()).toContain('Redis Down');
    expect(health()).toContain('RabbitMQ Working');
  });

  it('shows the Task service as down when nothing answers', async () => {
    await new Promise(resolve => setTimeout(resolve));
    page.backend.expectOne(`${api}/admin/health`).error(new ProgressEvent('error'));
    page.show();
    expect(page.find('.health-grid').textContent!.replace(/\s+/g, ' ')).toContain('Task service Down');
  });
});
