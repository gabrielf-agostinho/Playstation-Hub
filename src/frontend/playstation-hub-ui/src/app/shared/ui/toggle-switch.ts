import { ChangeDetectionStrategy, Component, forwardRef, input, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

@Component({
  selector: 'hub-toggle-switch',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => ToggleSwitch), multi: true }],
  template: `
    <button
      type="button"
      role="switch"
      class="toggle"
      [attr.aria-checked]="value()"
      [attr.aria-label]="label()"
      [disabled]="disabled()"
      (click)="toggle()"
    >
      <span></span>
    </button>
  `,
})
export class ToggleSwitch implements ControlValueAccessor {
  readonly label = input.required<string>();

  protected readonly value = signal(false);
  protected readonly disabled = signal(false);
  private onChange: (value: boolean) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  writeValue(value: boolean | null): void {
    this.value.set(value ?? false);
  }

  registerOnChange(fn: (value: boolean) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected toggle(): void {
    this.value.update((current) => !current);
    this.onChange(this.value());
    this.onTouched();
  }
}
