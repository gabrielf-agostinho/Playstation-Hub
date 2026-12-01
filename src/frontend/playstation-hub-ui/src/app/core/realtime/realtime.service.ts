import { Injectable, OnDestroy, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import {
  DiscoverySnapshot,
  GameConsole,
  HostSettings,
  MonitoringSettings,
  Preferences,
  PsnAccount,
  PsnSync,
  RemotePlaySession,
  RemotePlaySettings,
} from '../api/api.models';

export type RealtimeState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting' | 'server-stopped';

const retryDelaysMs = [0, 2_000, 5_000, 10_000, 30_000];
const maxRetryDelayMs = 30_000;

/**
 * Single SignalR connection to the backend events hub. It reconnects on its own and keeps
 * retrying after SignalR's built-in policy gives up, so a backend restart heals without a reload.
 */
@Injectable({ providedIn: 'root' })
export class RealtimeService implements OnDestroy {
  private connection: HubConnection | null = null;
  private retryTimer: ReturnType<typeof setTimeout> | null = null;
  private retryAttempt = 0;
  private wanted = false;

  private readonly connectionState = signal<RealtimeState>('disconnected');
  private readonly clients = signal<number | null>(null);

  readonly state = this.connectionState.asReadonly();
  readonly connectedClients = this.clients.asReadonly();

  readonly preferencesChanged = new Subject<Preferences>();
  readonly hostSettingsChanged = new Subject<HostSettings>();
  readonly consoleSaved = new Subject<GameConsole>();
  readonly consoleRemoved = new Subject<string>();
  readonly discoveryChanged = new Subject<DiscoverySnapshot>();
  readonly monitoringSettingsChanged = new Subject<MonitoringSettings>();
  readonly remotePlaySessionChanged = new Subject<RemotePlaySession>();
  readonly remotePlaySettingsChanged = new Subject<RemotePlaySettings>();
  /** Emits null when the account is disconnected. */
  readonly psnAccountChanged = new Subject<PsnAccount | null>();
  readonly gamesChanged = new Subject<void>();
  readonly psnSyncChanged = new Subject<PsnSync>();
  readonly trophiesChanged = new Subject<void>();
  /** Emits after every (re)connection so consumers can refetch state they may have missed. */
  readonly connected = new Subject<void>();

  start(): void {
    this.wanted = true;
    if (this.connection) {
      return;
    }

    this.connection = this.createConnection();
    void this.connect();
  }

  async stop(): Promise<void> {
    this.wanted = false;
    this.clearRetry();
    const connection = this.connection;
    this.connection = null;
    this.connectionState.set('disconnected');
    this.clients.set(null);
    await connection?.stop();
  }

  ngOnDestroy(): void {
    void this.stop();
  }

  private createConnection(): HubConnection {
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/events')
      .withAutomaticReconnect(retryDelaysMs)
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('PreferencesChanged', (preferences: Preferences) => this.preferencesChanged.next(preferences));
    connection.on('HostSettingsChanged', (settings: HostSettings) => this.hostSettingsChanged.next(settings));
    connection.on('ConsoleAdded', (console: GameConsole) => this.consoleSaved.next(console));
    connection.on('ConsoleUpdated', (console: GameConsole) => this.consoleSaved.next(console));
    connection.on('ConsoleRemoved', (id: string) => this.consoleRemoved.next(id));
    connection.on('ConsoleStatusChanged', (console: GameConsole) => this.consoleSaved.next(console));
    connection.on('MonitoringSettingsChanged', (settings: MonitoringSettings) => this.monitoringSettingsChanged.next(settings));
    connection.on('RemotePlaySessionChanged', (session: RemotePlaySession) => this.remotePlaySessionChanged.next(session));
    connection.on('RemotePlaySettingsChanged', (settings: RemotePlaySettings) => this.remotePlaySettingsChanged.next(settings));
    connection.on('PsnAccountChanged', (account: PsnAccount | null) => this.psnAccountChanged.next(account));
    connection.on('GamesChanged', () => this.gamesChanged.next());
    connection.on('PsnSyncChanged', (sync: PsnSync) => this.psnSyncChanged.next(sync));
    connection.on('TrophiesChanged', () => this.trophiesChanged.next());
    connection.on('DiscoveryChanged', (snapshot: DiscoverySnapshot) => this.discoveryChanged.next(snapshot));
    connection.on('ConnectedClientsChanged', (count: number) => this.clients.set(count));
    connection.on('ServerStopping', () => this.connectionState.set('server-stopped'));

    connection.onreconnecting(() => this.connectionState.set('reconnecting'));
    connection.onreconnected(() => this.markConnected());
    connection.onclose(() => {
      this.clients.set(null);
      if (this.wanted) {
        this.scheduleRetry();
      }
    });

    return connection;
  }

  private async connect(): Promise<void> {
    const connection = this.connection;
    if (!connection || connection.state !== HubConnectionState.Disconnected) {
      return;
    }

    if (this.connectionState() !== 'server-stopped') {
      this.connectionState.set(this.retryAttempt === 0 ? 'connecting' : 'reconnecting');
    }

    try {
      await connection.start();
      this.markConnected();
    } catch {
      if (this.wanted) {
        this.scheduleRetry();
      }
    }
  }

  private markConnected(): void {
    this.retryAttempt = 0;
    this.connectionState.set('connected');
    this.connected.next();
  }

  private scheduleRetry(): void {
    this.clearRetry();
    if (this.connectionState() !== 'server-stopped') {
      this.connectionState.set('reconnecting');
    }

    const delay = Math.min(1_000 * 2 ** this.retryAttempt, maxRetryDelayMs);
    this.retryAttempt++;
    this.retryTimer = setTimeout(() => void this.connect(), delay);
  }

  private clearRetry(): void {
    if (this.retryTimer) {
      clearTimeout(this.retryTimer);
      this.retryTimer = null;
    }
  }
}
