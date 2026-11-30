import { Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { GameConsole, SaveConsole, WakeResult } from '../api/api.models';
import { HubApi } from '../api/hub-api';
import { RealtimeService } from '../realtime/realtime.service';

const byName = (a: GameConsole, b: GameConsole) => a.name.localeCompare(b.name, 'pt-BR');

/** Registered consoles, kept in sync with changes made on any device. */
@Injectable({ providedIn: 'root' })
export class ConsoleStore {
  private readonly api = inject(HubApi);
  private readonly items = signal<GameConsole[] | null>(null);

  /** `null` until the first load completes. */
  readonly consoles = this.items.asReadonly();
  readonly loaded = computed(() => this.items() !== null);

  constructor() {
    const realtime = inject(RealtimeService);
    realtime.consoleSaved.pipe(takeUntilDestroyed()).subscribe((console) => this.upsert(console));
    realtime.consoleRemoved.pipe(takeUntilDestroyed()).subscribe((id) => this.drop(id));
    realtime.connected.pipe(takeUntilDestroyed()).subscribe(() => void this.load().catch(() => undefined));
  }

  async load(): Promise<void> {
    this.items.set([...(await firstValueFrom(this.api.listConsoles()))].sort(byName));
  }

  async create(console: SaveConsole): Promise<GameConsole> {
    const created = await firstValueFrom(this.api.createConsole(console));
    this.upsert(created);
    return created;
  }

  async update(id: string, console: SaveConsole): Promise<GameConsole> {
    const updated = await firstValueFrom(this.api.updateConsole(id, console));
    this.upsert(updated);
    return updated;
  }

  async check(id: string): Promise<GameConsole> {
    const checked = await firstValueFrom(this.api.checkConsole(id));
    this.upsert(checked);
    return checked;
  }

  async importChiakiPairing(id: string, macAddress: string, content: string | null): Promise<GameConsole> {
    const paired = await firstValueFrom(this.api.importChiakiPairing(id, macAddress, content));
    this.upsert(paired);
    return paired;
  }

  async wake(id: string): Promise<WakeResult> {
    const result = await firstValueFrom(this.api.wakeConsole(id));
    this.upsert(result.console);
    return result;
  }

  async removePairing(id: string): Promise<GameConsole> {
    const unpaired = await firstValueFrom(this.api.removePairing(id));
    this.upsert(unpaired);
    return unpaired;
  }

  async remove(id: string): Promise<void> {
    await firstValueFrom(this.api.deleteConsole(id));
    this.drop(id);
  }

  private upsert(console: GameConsole): void {
    this.items.update((items) => [...(items ?? []).filter((c) => c.id !== console.id), console].sort(byName));
  }

  private drop(id: string): void {
    this.items.update((items) => items?.filter((c) => c.id !== id) ?? null);
  }
}
