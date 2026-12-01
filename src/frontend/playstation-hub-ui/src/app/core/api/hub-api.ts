import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ChiakiHosts,
  EarnedTrophy,
  Paged,
  PlaySession,
  PlaySessionPage,
  PsnSync,
  TrophySummary,
  TrophyTitle,
  Trophy,
  Game,
  GamePage,
  GameQuery,
  SaveGame,
  PsnAccount,
  PsnStatus,
  RemotePlaySession,
  RemotePlaySessionPage,
  RemotePlaySettings,
  RemotePlaySettingsUpdate,
  RemotePlayStatus,
  WakeResult,
  ConnectionHistoryPage,
  ConnectionHistoryQuery,
  DiscoverySnapshot,
  GameConsole,
  HostSettings,
  HostSettingsUpdate,
  MonitoringSettings,
  MonitoringSettingsUpdate,
  Preferences,
  PreferencesUpdate,
  SaveConsole,
  SessionState,
  SystemStatusResponse,
} from './api.models';

@Injectable({ providedIn: 'root' })
export class HubApi {
  private readonly http = inject(HttpClient);

  getSession(): Observable<SessionState> {
    return this.http.get<SessionState>('/api/auth/session');
  }

  login(password: string): Observable<void> {
    return this.http.post<void>('/api/auth/login', { password });
  }

  setup(password: string): Observable<void> {
    return this.http.post<void>('/api/auth/setup', { password });
  }

  logout(): Observable<void> {
    return this.http.post<void>('/api/auth/logout', {});
  }

  changePassword(currentPassword: string, newPassword: string): Observable<void> {
    return this.http.post<void>('/api/auth/password', { currentPassword, newPassword });
  }

  getPreferences(): Observable<Preferences> {
    return this.http.get<Preferences>('/api/settings/preferences');
  }

  updatePreferences(update: PreferencesUpdate): Observable<Preferences> {
    return this.http.put<Preferences>('/api/settings/preferences', update);
  }

  getHostSettings(): Observable<HostSettings> {
    return this.http.get<HostSettings>('/api/settings/host');
  }

  updateHostSettings(update: HostSettingsUpdate): Observable<HostSettings> {
    return this.http.put<HostSettings>('/api/settings/host', update);
  }

  getSystemStatus(): Observable<SystemStatusResponse> {
    return this.http.get<SystemStatusResponse>('/api/system/status');
  }

  listConsoles(): Observable<GameConsole[]> {
    return this.http.get<GameConsole[]>('/api/consoles');
  }

  createConsole(console: SaveConsole): Observable<GameConsole> {
    return this.http.post<GameConsole>('/api/consoles', console);
  }

  updateConsole(id: string, console: SaveConsole): Observable<GameConsole> {
    return this.http.put<GameConsole>(`/api/consoles/${id}`, console);
  }

  deleteConsole(id: string): Observable<void> {
    return this.http.delete<void>(`/api/consoles/${id}`);
  }

  checkConsole(id: string): Observable<GameConsole> {
    return this.http.post<GameConsole>(`/api/consoles/${id}/check`, {});
  }

  getConnectionHistory(query: ConnectionHistoryQuery): Observable<ConnectionHistoryPage> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== null && value !== undefined && value !== '') {
        params = params.set(key, String(value));
      }
    }
    return this.http.get<ConnectionHistoryPage>('/api/consoles/history', { params });
  }

  /** Without content, the hub reads Chiaki-ng's settings on its own computer. */
  listChiakiHosts(content: string | null): Observable<ChiakiHosts> {
    return this.http.post<ChiakiHosts>('/api/consoles/pairing/chiaki/hosts', { content });
  }

  importChiakiPairing(consoleId: string, macAddress: string, content: string | null): Observable<GameConsole> {
    return this.http.post<GameConsole>(`/api/consoles/${consoleId}/pairing/chiaki`, { macAddress, content });
  }

  wakeConsole(consoleId: string): Observable<WakeResult> {
    return this.http.post<WakeResult>(`/api/consoles/${consoleId}/wake`, {});
  }

  removePairing(consoleId: string): Observable<GameConsole> {
    return this.http.delete<GameConsole>(`/api/consoles/${consoleId}/pairing`);
  }

  getRemotePlayStatus(): Observable<RemotePlayStatus> {
    return this.http.get<RemotePlayStatus>('/api/remote-play/status');
  }

  startRemotePlay(consoleId: string): Observable<RemotePlaySession> {
    return this.http.post<RemotePlaySession>('/api/remote-play/sessions', { consoleId });
  }

  stopRemotePlay(sessionId: string): Observable<void> {
    return this.http.post<void>(`/api/remote-play/sessions/${sessionId}/stop`, {});
  }

  listRemotePlaySessions(page: number, pageSize: number): Observable<RemotePlaySessionPage> {
    return this.http.get<RemotePlaySessionPage>('/api/remote-play/sessions', { params: { page, pageSize } });
  }

  updateRemotePlaySettings(update: RemotePlaySettingsUpdate): Observable<RemotePlaySettings> {
    return this.http.put<RemotePlaySettings>('/api/settings/remote-play', update);
  }

  getPsnStatus(): Observable<PsnStatus> {
    return this.http.get<PsnStatus>('/api/psn/account');
  }

  connectPsn(npsso: string, acceptRisks: boolean): Observable<PsnAccount> {
    return this.http.post<PsnAccount>('/api/psn/account', { npsso, acceptRisks });
  }

  refreshPsnProfile(): Observable<PsnAccount> {
    return this.http.post<PsnAccount>('/api/psn/account/refresh', {});
  }

  disconnectPsn(): Observable<void> {
    return this.http.delete<void>('/api/psn/account');
  }

  listGames(query: GameQuery): Observable<GamePage> {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== null && value !== undefined && value !== '') {
        params = params.set(key, String(value));
      }
    }
    return this.http.get<GamePage>('/api/games', { params });
  }

  addGame(game: SaveGame): Observable<Game> {
    return this.http.post<Game>('/api/games', game);
  }

  updateGame(id: string, game: SaveGame): Observable<Game> {
    return this.http.put<Game>(`/api/games/${id}`, game);
  }

  deleteGame(id: string): Observable<void> {
    return this.http.delete<void>(`/api/games/${id}`);
  }

  uploadGameCover(id: string, file: File): Observable<Game> {
    const form = new FormData();
    form.append('file', file);
    return this.http.put<Game>(`/api/games/${id}/cover`, form);
  }

  listGameSessions(gameId: string, page: number, pageSize = 20): Observable<PlaySessionPage> {
    return this.http.get<PlaySessionPage>(`/api/games/${gameId}/sessions`, { params: { page, pageSize } });
  }

  addGameSession(gameId: string, startedAt: string, durationMinutes: number): Observable<PlaySession> {
    return this.http.post<PlaySession>(`/api/games/${gameId}/sessions`, { startedAt, durationMinutes });
  }

  getPsnSync(): Observable<PsnSync> {
    return this.http.get<PsnSync>('/api/psn/sync');
  }

  startPsnSync(): Observable<PsnSync> {
    return this.http.post<PsnSync>('/api/psn/sync', {});
  }

  configurePsnSync(enabled: boolean, intervalHours: number): Observable<PsnAccount> {
    return this.http.put<PsnAccount>('/api/psn/sync-settings', { enabled, intervalHours });
  }

  getTrophySummary(): Observable<TrophySummary> {
    return this.http.get<TrophySummary>('/api/trophies/summary');
  }

  listTrophyTitles(search: string, page: number, pageSize = 24): Observable<Paged<TrophyTitle>> {
    return this.http.get<Paged<TrophyTitle>>('/api/trophies/titles', { params: { search, page, pageSize } });
  }

  getTrophyTitle(id: string): Observable<{ title: TrophyTitle; trophies: Trophy[] }> {
    return this.http.get<{ title: TrophyTitle; trophies: Trophy[] }>(`/api/trophies/titles/${id}`);
  }

  listEarnedTrophies(page: number, pageSize = 30): Observable<Paged<EarnedTrophy>> {
    return this.http.get<Paged<EarnedTrophy>>('/api/trophies/earned', { params: { page, pageSize } });
  }

  getMonitoringSettings(): Observable<MonitoringSettings> {
    return this.http.get<MonitoringSettings>('/api/settings/monitoring');
  }

  updateMonitoringSettings(update: MonitoringSettingsUpdate): Observable<MonitoringSettings> {
    return this.http.put<MonitoringSettings>('/api/settings/monitoring', update);
  }

  getDiscovery(): Observable<DiscoverySnapshot> {
    return this.http.get<DiscoverySnapshot>('/api/consoles/discovery');
  }

  startDiscovery(): Observable<DiscoverySnapshot> {
    return this.http.post<DiscoverySnapshot>('/api/consoles/discovery', {});
  }

  cancelDiscovery(): Observable<void> {
    return this.http.delete<void>('/api/consoles/discovery');
  }
}
