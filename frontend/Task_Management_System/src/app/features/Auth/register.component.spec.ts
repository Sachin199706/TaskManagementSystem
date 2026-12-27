import { api, openPage, Page } from '../../testing/page';

describe('register page', () => {
  let page: Page;
  beforeEach(async () => page = await openPage('/auth/register', null));
  afterEach(() => localStorage.clear());

  const valid = {
    username: 'asha', displayName: 'Asha Rao', email: 'asha@example.com',
    password: 'Passw0rd', confirmPassword: 'Passw0rd'
  };
  const submit = (values: Record<string, string>) => {
    for (const [name, value] of Object.entries(values)) page.fill(`[formControlName=${name}]`, value);
    page.click('button[type=submit]');
  };

  const mistakes: [Partial<typeof valid>, string][] = [
    [{ username: 'ab' }, 'Min 3 characters required'],
    [{ displayName: '' }, 'Display name required'],
    [{ email: 'asha' }, 'Valid email required'],
    [{ password: 'password', confirmPassword: 'password' }, 'uppercase & number'],
    [{ confirmPassword: 'Passw0rd2' }, 'Passwords do not match'],
  ];
  for (const [change, message] of mistakes) {
    it(`does not send the form with ${JSON.stringify(change)}`, () => {
      submit({ ...valid, ...change });
      expect(page.text()).toContain(message);
      page.backend.expectNone(`${api}/auth/register`);
    });
  }

  it('creates the account without sending the repeated password, and opens the dashboard', () => {
    submit(valid);
    const request = page.backend.expectOne(`${api}/auth/register`);
    const { confirmPassword, ...sent } = valid;
    expect(request.request.body).toEqual(sent);
    request.flush({ accessToken: 'a', refreshToken: 'r', userId: 1, role: 'User' });
    expect(page.connect).toHaveBeenCalled();
    expect(page.navigate).toHaveBeenCalledWith(['/dashboard']);
  });

  it('shows every reason when the account is refused', () => {
    submit(valid);
    page.backend.expectOne(`${api}/auth/register`).flush(
      { errors: ['Username is already taken.', 'Email is already taken.'] }, { status: 409, statusText: 'Conflict' });
    page.show();
    expect(page.find('.alert-error').textContent).toBe('Username is already taken., Email is already taken.');
    expect(page.find<HTMLButtonElement>('button[type=submit]').disabled).toBeFalse();
  });
});
