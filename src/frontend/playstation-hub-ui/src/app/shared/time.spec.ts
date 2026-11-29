import { formatDuration } from './time';

describe('formatDuration', () => {
  it.each([
    [0, 'menos de 1 min'],
    [5 * 60_000, '5 min'],
    [(2 * 60 + 3) * 60_000, '2h 3min'],
    [(26 * 60) * 60_000, '1d 2h'],
  ])('formats %d ms as %s', (milliseconds, expected) => {
    expect(formatDuration(milliseconds)).toBe(expected);
  });
});
