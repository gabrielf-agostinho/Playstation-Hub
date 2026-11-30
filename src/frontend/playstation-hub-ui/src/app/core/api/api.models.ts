export type AccentColor = 'blue' | 'violet';
export type HostMode = 'standalone' | 'desktop';
export type ComponentHealth = 'healthy' | 'unavailable';
export type ModuleAvailability = 'available' | 'notImplemented';
export type SessionMethod = 'password' | 'desktop';

export interface SessionState {
  authenticated: boolean;
  method: SessionMethod | null;
  setupRequired: boolean;
  setupAllowed: boolean;
  desktopMode: boolean;
}

export interface Preferences {
  hubName: string;
  accentColor: AccentColor;
  reduceMotion: boolean;
  sidebarCollapsed: boolean;
  updatedAt: string;
}

export type PreferencesUpdate = Omit<Preferences, 'updatedAt'>;

export interface HostSettings {
  listenAddress: string;
  port: number;
  useHttps: boolean;
  isLoopbackOnly: boolean;
  activeListenAddress: string;
  activePort: number;
  activeUseHttps: boolean;
  restartRequired: boolean;
}

export type HostSettingsUpdate = Pick<HostSettings, 'listenAddress' | 'port' | 'useHttps'>;

export interface ModuleStatus {
  key: string;
  name: string;
  availability: ModuleAvailability;
  plannedPhase: number;
}

export interface SystemStatus {
  version: string;
  mode: HostMode;
  operatingSystem: string;
  startedAt: string;
  checkedAt: string;
  database: ComponentHealth;
  modules: ModuleStatus[];
}

export interface SystemStatusResponse {
  system: SystemStatus;
  connectedClients: number;
}

export interface GameConsole {
  id: string;
  name: string;
  ipAddress: string;
  macAddress: string | null;
  hostId: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface SaveConsole {
  name: string;
  ipAddress: string;
  macAddress: string | null;
  hostId: string | null;
}

export type ConsolePowerState = 'on' | 'standby';
export type DiscoveryStatus = 'idle' | 'running' | 'completed' | 'cancelled' | 'failed';

export interface DiscoveredConsole {
  ipAddress: string;
  hostId: string | null;
  hostName: string | null;
  hostType: string | null;
  powerState: ConsolePowerState;
  systemVersion: string | null;
}

export interface DiscoverySnapshot {
  status: DiscoveryStatus;
  startedAt: string | null;
  finishedAt: string | null;
  durationSeconds: number;
  consoles: DiscoveredConsole[];
  error: string | null;
}

/** Shape of ASP.NET Core problem details returned by the backend. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}
