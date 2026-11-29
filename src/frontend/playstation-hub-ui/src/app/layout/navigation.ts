import {
  LucideBot,
  LucideGamepad2,
  LucideIconInput,
  LucideLayoutDashboard,
  LucideMonitorPlay,
  LucideSettings,
  LucideTrophy,
  LucideTv,
  LucideWorkflow,
} from '@lucide/angular';

export interface NavigationItem {
  path: string;
  label: string;
  icon: LucideIconInput;
  /** Shown in the compact mobile bar; the rest go to the "Mais" sheet. */
  primary: boolean;
}

export const navigationItems: readonly NavigationItem[] = [
  { path: '/dashboard', label: 'Dashboard', icon: LucideLayoutDashboard, primary: true },
  { path: '/console', label: 'Console', icon: LucideTv, primary: true },
  { path: '/games', label: 'Games', icon: LucideGamepad2, primary: true },
  { path: '/remote-play', label: 'Remote Play', icon: LucideMonitorPlay, primary: true },
  { path: '/achievements', label: 'Achievements', icon: LucideTrophy, primary: false },
  { path: '/automation', label: 'Automation', icon: LucideWorkflow, primary: false },
  { path: '/assistant', label: 'AI Assistant', icon: LucideBot, primary: false },
  { path: '/settings', label: 'Settings', icon: LucideSettings, primary: false },
];
