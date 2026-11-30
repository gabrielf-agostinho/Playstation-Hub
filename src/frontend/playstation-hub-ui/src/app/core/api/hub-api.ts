import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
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
