import { ChangeDetectionStrategy, Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';
import {
  LucideDynamicIcon,
  LucideEllipsis,
  LucideLogOut,
  LucidePanelLeftClose,
  LucidePanelLeftOpen,
  LucideX,
} from '@lucide/angular';
import { SessionStore } from '../core/auth/session.store';
import { PreferencesStore } from '../core/preferences/preferences.store';
import { RealtimeService } from '../core/realtime/realtime.service';
import { HubLogo } from '../shared/ui/hub-logo';
import { navigationItems } from './navigation';
import { RealtimeIndicator } from './realtime-indicator';

@Component({
  selector: 'hub-shell',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    LucideDynamicIcon,
    LucideLogOut,
    LucidePanelLeftClose,
    LucidePanelLeftOpen,
    LucideEllipsis,
    LucideX,
    HubLogo,
    RealtimeIndicator,
  ],
  templateUrl: './shell.html',
})
export class Shell implements OnInit, OnDestroy {
  private readonly realtime = inject(RealtimeService);
  private readonly sessionStore = inject(SessionStore);
  private readonly router = inject(Router);
  protected readonly preferences = inject(PreferencesStore);

  protected readonly items = navigationItems;
  protected readonly primaryItems = navigationItems.filter((item) => item.primary);
  protected readonly secondaryItems = navigationItems.filter((item) => !item.primary);
  protected readonly collapsed = computed(() => this.preferences.preferences()?.sidebarCollapsed ?? false);
  protected readonly canSignOut = computed(() => this.sessionStore.session().method === 'password');
  protected readonly moreOpen = signal(false);
  protected readonly secondaryActive = signal(false);

  constructor() {
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((event) => {
        this.moreOpen.set(false);
        this.secondaryActive.set(this.secondaryItems.some((item) => event.urlAfterRedirects.startsWith(item.path)));
      });
  }

  ngOnInit(): void {
    this.realtime.start();
    void this.preferences.load();
  }

  ngOnDestroy(): void {
    void this.realtime.stop();
  }

  protected toggleSidebar(): void {
    void this.preferences.update({ sidebarCollapsed: !this.collapsed() });
  }

  protected async signOut(): Promise<void> {
    await this.realtime.stop();
    await this.sessionStore.logout();
    await this.router.navigate(['/login']);
  }
}
