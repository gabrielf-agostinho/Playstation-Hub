import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  HostSettings,
  HostSettingsUpdate,
  Preferences,
  PreferencesUpdate,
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
}
