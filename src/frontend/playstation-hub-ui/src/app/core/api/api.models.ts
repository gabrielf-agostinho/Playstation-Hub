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

export type ConsoleState = 'unknown' | 'online' | 'standby' | 'offline' | 'stale';
export type NetworkReachability = 'unknown' | 'reachable' | 'unreachable';

export interface ConsoleStatus {
  /** State to display, as computed by the backend when the payload was produced. */
  state: ConsoleState;
  lastKnownState: ConsoleState;
  reachability: NetworkReachability;
  identityMismatch: boolean;
  lastCheckedAt: string | null;
  lastSeenAt: string | null;
  stateChangedAt: string | null;
  /** After this instant the evidence is no longer trusted and the state is stale. */
  expiresAt: string | null;
  /** Title running at the last check (only while online). */
  runningAppName: string | null;
  lastActivityName: string | null;
  lastActivityAt: string | null;
}

export interface ConsolePairing {
  source: 'chiakiNg';
  pairedAt: string;
}

export interface ChiakiHost {
  nickname: string | null;
  macAddress: string | null;
  isPs5: boolean;
  hasKeys: boolean;
  canWake: boolean;
  matchedConsoleId: string | null;
  matchedConsoleName: string | null;
}

export interface ChiakiHosts {
  found: boolean;
  location: string | null;
  hosts: ChiakiHost[];
}

export interface GameConsole {
  id: string;
  name: string;
  ipAddress: string;
  macAddress: string | null;
  hostId: string | null;
  status: ConsoleStatus;
  pairing: ConsolePairing | null;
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

export interface MonitoringSettings {
  enabled: boolean;
  intervalSeconds: number;
  minimumIntervalSeconds: number;
  maximumIntervalSeconds: number;
  freshnessWindowSeconds: number;
  historyRetentionDays: number;
  updatedAt: string;
}

export type MonitoringSettingsUpdate = Pick<MonitoringSettings, 'enabled' | 'intervalSeconds' | 'historyRetentionDays'>;

export type ConnectionEventKind = 'check' | 'stateChanged' | 'wakeRequested' | 'wakeSucceeded' | 'wakeFailed';

export type WakeOutcome = 'succeeded' | 'alreadyOn' | 'timedOut' | 'failed';

export interface WakeResult {
  outcome: WakeOutcome;
  message: string;
  elapsedSeconds: number;
  console: GameConsole;
}

export interface ConnectionEvent {
  id: number;
  consoleId: string;
  consoleName: string;
  occurredAt: string;
  kind: ConnectionEventKind;
  state: ConsoleState;
  previousState: ConsoleState | null;
  reachability: NetworkReachability;
  detail: string | null;
}

export interface ConnectionHistoryPage {
  items: ConnectionEvent[];
  page: number;
  pageSize: number;
  total: number;
}

export interface ConnectionHistoryQuery {
  consoleId?: string | null;
  from?: string | null;
  to?: string | null;
  includeChecks?: boolean;
  page?: number;
  pageSize?: number;
}

export type ChiakiInstallationKind = 'native' | 'flatpak' | 'appImage';
export type RemotePlayWindowMode = 'window' | 'fullscreen' | 'zoom' | 'stretch';
export type RemotePlaySessionState = 'starting' | 'active' | 'ended' | 'failed' | 'interrupted';
export type RemotePlayProblem =
  | 'clientNotInstalled'
  | 'noGraphicalSession'
  | 'clientConfigUnreadable'
  | 'consoleIdentityMissing'
  | 'notRegisteredInClient';

export interface ChiakiInstallation {
  kind: ChiakiInstallationKind;
  location: string;
  version: string | null;
  isCustom: boolean;
}

export interface ConsoleReadiness {
  consoleId: string;
  consoleName: string;
  ipAddress: string;
  clientRegistration: string | null;
  problems: { code: RemotePlayProblem; message: string }[];
  ready: boolean;
}

export interface RemotePlaySettings {
  customExecutablePath: string | null;
  windowMode: RemotePlayWindowMode;
  updatedAt: string;
}

export type RemotePlaySettingsUpdate = Pick<RemotePlaySettings, 'customExecutablePath' | 'windowMode'>;

export interface RemotePlaySession {
  id: string;
  consoleId: string;
  consoleName: string;
  state: RemotePlaySessionState;
  client: string;
  startedAt: string;
  endedAt: string | null;
  durationSeconds: number | null;
  exitCode: number | null;
  error: string | null;
  stoppedByUser: boolean;
}

export interface RemotePlayStatus {
  installation: ChiakiInstallation | null;
  graphicalSession: boolean;
  clientConfigLocation: string | null;
  settings: RemotePlaySettings;
  consoles: ConsoleReadiness[];
  currentSession: RemotePlaySession | null;
}

export interface RemotePlaySessionPage {
  items: RemotePlaySession[];
  page: number;
  pageSize: number;
  total: number;
}

export interface TrophyCounts {
  bronze: number;
  silver: number;
  gold: number;
  platinum: number;
}

export interface PsnAccount {
  onlineId: string;
  avatarImageId: string | null;
  isPlus: boolean;
  trophyLevel: number | null;
  trophyProgress: number | null;
  trophyTier: number | null;
  earnedTrophies: TrophyCounts | null;
  status: 'connected' | 'reconnectRequired';
  lastError: string | null;
  connectedAt: string;
  profileSyncedAt: string;
  refreshTokenExpiresAt: string | null;
}

export interface PsnStatus {
  account: PsnAccount | null;
  secretStorageKind: 'operatingSystemVault' | 'encryptedFile';
  secretStorage: string;
}

export type GamePlatform = 'ps5' | 'ps4' | 'ps3' | 'psVita' | 'pc' | 'other';
export type GameSort = 'title' | 'recentlyAdded';

export interface Game {
  id: string;
  title: string;
  titleId: string | null;
  platform: GamePlatform;
  category: string | null;
  coverImageId: string | null;
  source: 'manual' | 'psn';
  createdAt: string;
  updatedAt: string;
}

export interface GamePage {
  items: Game[];
  page: number;
  pageSize: number;
  total: number;
  categories: string[];
}

export interface GameQuery {
  search?: string;
  platform?: GamePlatform | null;
  category?: string | null;
  sort?: GameSort;
  page?: number;
  pageSize?: number;
}

export type SaveGame = Pick<Game, 'title' | 'titleId' | 'platform' | 'category'>;

/** Shape of ASP.NET Core problem details returned by the backend. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
}
