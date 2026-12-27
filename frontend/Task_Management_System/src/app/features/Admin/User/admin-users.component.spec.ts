import { api, openPage, Page, refused } from '../../../testing/page';

describe('user management page', () => {
  const user = (id: number, displayName: string, role: string) => ({
    id, displayName, role, username: displayName.toLowerCase(), email: `${id}@example.com`, isActive: true,
    createdAt: '2027-01-01T10:00:00Z'
  });
  let page: Page;
  const rows = () => Array.from(page.el.querySelectorAll('tbody tr')).map(r => r.textContent!.replace(/\s+/g, ' '));

  beforeEach(async () => {
    page = await openPage('/admin/users', 'Admin');
    page.backend.expectOne(`${api}/users?page=1&pageSize=100`)
      .flush({ items: [user(1, 'Asha', 'Admin'), user(2, 'Ravi', 'User')], total: 2 });
    page.show();
  });
  afterEach(() => localStorage.clear());

  it('finds users by name and email', () => {
    expect(rows().length).toBe(2);
    page.fill('.search-input', 'RAV');
    expect(rows().length).toBe(1);
    page.fill('.search-input', '1@example');
    expect(rows()[0]).toContain('Asha');
    page.fill('.search-input', 'nobody');
    expect(page.text()).toContain('No users found.');
  });

  it('changes a role', () => {
    page.click('button', 'Make Admin');
    const request = page.backend.expectOne({ url: `${api}/users/2/role`, method: 'PUT' });
    expect(request.request.body).toEqual({ role: 'Admin' });
    request.flush(null);
    page.show();
    expect(rows()[1]).toContain('Make User');
    expect(page.toasts()).toEqual(['Ravi is now Admin']);
  });

  it('keeps the role when the change is refused', () => {
    page.click('button', 'Make User');
    page.backend.expectOne(`${api}/users/1/role`).flush(...refused('You cannot change your own role.', 409));
    page.show();
    expect(rows()[0]).toContain('Make User');
    expect(page.toasts()).toEqual(['Failed to update role.']);
  });

  it('deactivates a user, but only after a yes', () => {
    const confirm = spyOn(window, 'confirm').and.returnValue(false);
    const deactivateRavi = () => page.el.querySelectorAll<HTMLElement>('.btn-action.danger')[1].click();
    deactivateRavi();
    page.backend.expectNone(`${api}/users/2`);

    confirm.and.returnValue(true);
    deactivateRavi();
    page.backend.expectOne({ url: `${api}/users/2`, method: 'DELETE' }).flush(...refused('No', 500));
    page.show();
    expect(rows()[1]).toContain('● Active');

    deactivateRavi();
    page.backend.expectOne({ url: `${api}/users/2`, method: 'DELETE' }).flush(null);
    page.show();
    expect(rows()[1]).toContain('○ Inactive');
    expect(rows()[1]).not.toContain('Make Admin');
    expect(page.toasts()).toEqual(['Failed to deactivate user.', 'User deactivated.']);
  });
});

describe('user management page without an answer', () => {
  it('says that the users could not be loaded', async () => {
    const page = await openPage('/admin/users', 'Admin');
    page.backend.expectOne(`${api}/users?page=1&pageSize=100`).flush(...refused('Down', 503));
    page.show();
    expect(page.toasts()).toEqual(['Failed to load users.']);
    expect(page.text()).not.toContain('Loading users...');
    localStorage.clear();
  });
});
