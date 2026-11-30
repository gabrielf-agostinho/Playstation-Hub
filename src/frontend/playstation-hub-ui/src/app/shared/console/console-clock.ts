import { DestroyRef, inject, signal } from '@angular/core';

/** A "now" signal that ticks so relative times and expiring states update while the page stays open. */
export function consoleClock(intervalMs = 5_000) {
  const now = signal(Date.now());
  const timer = setInterval(() => now.set(Date.now()), intervalMs);
  inject(DestroyRef).onDestroy(() => clearInterval(timer));
  return now.asReadonly();
}
