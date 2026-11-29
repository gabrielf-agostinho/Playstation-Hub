import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './api.models';

/** Extracts a user-facing message from a failed request. */
export function describeError(error: unknown, fallback = 'Não foi possível concluir a operação.'): string {
  if (!(error instanceof HttpErrorResponse)) {
    return fallback;
  }

  if (error.status === 0) {
    return 'O servidor do PlayStation Hub não respondeu. Verifique se ele está em execução.';
  }

  if (error.status === 429) {
    return 'Muitas tentativas. Aguarde um minuto e tente novamente.';
  }

  const problem = error.error as ProblemDetails | null;
  return problem?.detail ?? problem?.title ?? fallback;
}

/** Returns the validation message for one field, if the backend reported any. */
export function fieldError(error: unknown, field: string): string | null {
  if (!(error instanceof HttpErrorResponse)) {
    return null;
  }

  const problem = error.error as ProblemDetails | null;
  return problem?.errors?.[field]?.[0] ?? null;
}
