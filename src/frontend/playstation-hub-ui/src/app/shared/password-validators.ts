import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

export const passwordMinLength = 8;

export function matchingPasswords(passwordKey: string, confirmationKey: string): ValidatorFn {
  return (group: AbstractControl): ValidationErrors | null => {
    const password = group.get(passwordKey)?.value as string | undefined;
    const confirmation = group.get(confirmationKey)?.value as string | undefined;
    return password && confirmation && password !== confirmation ? { passwordMismatch: true } : null;
  };
}
