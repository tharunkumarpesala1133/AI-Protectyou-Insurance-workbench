import { dateOnlyAsUtcTimestamp, localDateOnly } from './date-input';

describe('date input helpers', () => {
  it('keeps the selected local calendar day when converting it for the API', () => {
    const selected = new Date(2026, 10, 21, 0, 15);

    expect(dateOnlyAsUtcTimestamp(selected)).toBe('2026-11-21T00:00:00.000Z');
  });

  it('starts the date control at local midnight without changing its day', () => {
    const today = localDateOnly(new Date(2026, 10, 21, 0, 15));

    expect(today.getFullYear()).toBe(2026);
    expect(today.getMonth()).toBe(10);
    expect(today.getDate()).toBe(21);
    expect(today.getHours()).toBe(0);
  });
});
