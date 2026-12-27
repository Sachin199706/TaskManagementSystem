import { isOverdue } from './date';

describe('isOverdue', () => {
  beforeEach(() => jasmine.clock().install().mockDate(new Date(2027, 1, 5, 23, 30)));
  afterEach(() => jasmine.clock().uninstall());

  it('starts the day after the due date', () => {
    expect(isOverdue('2027-02-04')).toBeTrue();
    expect(isOverdue('2027-02-05')).toBeFalse();
    expect(isOverdue('2027-02-06')).toBeFalse();
  });
});
