import { HttpErrorResponse } from '@angular/common/http';
import { describeError, fieldError } from './problem';

describe('problem helpers', () => {
  it('uses the backend detail when present', () => {
    const error = new HttpErrorResponse({ status: 400, error: { detail: 'O nome do hub é obrigatório.' } });
    expect(describeError(error)).toBe('O nome do hub é obrigatório.');
  });

  it('explains an unreachable server', () => {
    expect(describeError(new HttpErrorResponse({ status: 0 }))).toContain('não respondeu');
  });

  it('explains rate limiting', () => {
    expect(describeError(new HttpErrorResponse({ status: 429 }))).toContain('Muitas tentativas');
  });

  it('falls back for unknown errors', () => {
    expect(describeError(new Error('boom'), 'fallback')).toBe('fallback');
  });

  it('extracts field errors', () => {
    const error = new HttpErrorResponse({ status: 400, error: { errors: { hubName: ['Inválido'] } } });
    expect(fieldError(error, 'hubName')).toBe('Inválido');
    expect(fieldError(error, 'port')).toBeNull();
  });
});
