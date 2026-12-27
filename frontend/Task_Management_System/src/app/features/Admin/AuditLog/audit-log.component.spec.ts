import { api, openPage, Page } from '../../../testing/page';

describe('audit log page', () => {
  const log = {
    id: 1, taskId: 5, userId: 2, changeType: 'STATUS_CHANGED', oldValue: '=1+1', newValue: 'Say "hi", all',
    timestamp: '2027-01-01T10:00:00Z'
  };
  let page: Page;
  const answer = () => {
    const request = page.backend.expectOne(r => r.url === `${api}/admin/audit-logs`);
    request.flush({ items: [log], total: 60, page: 1, pageSize: 25 });
    page.show();
    return request.request.params;
  };

  beforeEach(async () => { page = await openPage('/admin/audit', 'Admin'); });
  afterEach(() => localStorage.clear());

  it('shows, filters and pages the changes', () => {
    expect(answer().has('changeType')).toBeFalse();
    expect(page.text()).toContain('STATUS CHANGED');
    expect(page.text()).toContain('Page 1 of 3');
    page.click('.pg-btn', 'Next');
    expect(answer().get('page')).toBe('2');

    page.fill('select', 'DELETED');
    const params = answer();
    expect(params.get('changeType')).toBe('DELETED');
    expect(params.get('page')).toBe('1');
  });

  it('exports a CSV that a spreadsheet does not run as a formula', () => {
    answer();
    let href = '';
    spyOn(HTMLAnchorElement.prototype, 'click').and.callFake(function (this: HTMLAnchorElement) { href = this.href; });
    page.click('.export-btn');
    expect(decodeURIComponent(href.split(',').slice(1).join(',')).split('\n')).toEqual([
      '"Time","TaskId","UserId","Change","OldValue","NewValue"',
      `"2027-01-01T10:00:00Z","5","2","STATUS_CHANGED","'=1+1","Say ""hi"", all"`
    ]);
  });
});
