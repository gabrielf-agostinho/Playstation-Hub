import { formatDuration, formatRelative } from './time';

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

describe('formatRelative', () => {
  const now = Date.parse('2026-11-30T12:00:00Z');

  it('describes past instants', () => {
    expect(formatRelative('2026-11-30T11:55:00Z', now)).toBe('há 5 minutos');
  });

  it('switches to days after a day', () => {
    expect(formatRelative('2026-11-27T10:00:00Z', now)).toBe('há 3 dias');
  });

  it('never describes a just-recorded instant as being in the future', () => {
    expect(formatRelative('2026-11-30T12:00:02Z', now)).toBe('agora');
  });
});
