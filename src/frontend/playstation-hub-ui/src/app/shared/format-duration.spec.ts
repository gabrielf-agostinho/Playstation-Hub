import { formatPlayTime } from './format-duration';

describe('formatPlayTime', () => {
  it.each([
    [null, null],
    [45 * 60, '45 min'],
    [3600, '1 h'],
    [228 * 3600 + 56 * 60 + 33, '228 h 57 min'],
  ])('formats %s seconds as %s', (seconds, expected) => {
    expect(formatPlayTime(seconds)).toBe(expected);
  });
});
