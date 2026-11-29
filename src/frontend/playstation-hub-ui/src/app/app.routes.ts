import { Routes } from '@angular/router';
import {
  LucideBot,
  LucideGamepad2,
  LucideMonitorPlay,
  LucideTrophy,
  LucideTv,
  LucideWorkflow,
} from '@lucide/angular';
import { authGuard, guestGuard, setupGuard } from './core/auth/auth.guards';
import { ModulePlaceholderData } from './features/module-placeholder/module-placeholder';

const placeholder = (path: string, title: string, data: ModulePlaceholderData) => ({
  path,
  title: `${title} · PlayStation Hub`,
  loadComponent: () => import('./features/module-placeholder/module-placeholder').then((m) => m.ModulePlaceholder),
  data,
});

export const routes: Routes = [
  {
    path: 'login',
    title: 'Entrar · PlayStation Hub',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login').then((m) => m.Login),
  },
  {
    path: 'setup',
    title: 'Configuração inicial · PlayStation Hub',
    canActivate: [setupGuard],
    loadComponent: () => import('./features/auth/setup').then((m) => m.Setup),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        title: 'Dashboard · PlayStation Hub',
        loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard),
      },
      placeholder('console', 'Console', {
        moduleKey: 'console',
        title: 'Console',
        description: 'Cadastro, descoberta e monitoramento do PlayStation 5.',
        icon: LucideTv,
        capabilities: ['Cadastro manual e por descoberta', 'Verificação de conectividade', 'Despertar o console', 'Histórico de conexões'],
      }),
      placeholder('games', 'Games', {
        moduleKey: 'games',
        title: 'Games',
        description: 'Biblioteca de jogos, tempo de jogo e histórico de utilização.',
        icon: LucideGamepad2,
        capabilities: ['Biblioteca com busca e filtros', 'Cadastro manual de jogos', 'Tempo de jogo', 'Histórico de utilização'],
      }),
      placeholder('remote-play', 'Remote Play', {
        moduleKey: 'remote-play',
        title: 'Remote Play',
        description: 'Sessões de Remote Play controladas pelo hub por meio do Chiaki-ng.',
        icon: LucideMonitorPlay,
        capabilities: ['Detecção do Chiaki-ng', 'Pareamento', 'Iniciar e encerrar sessões', 'Histórico de sessões'],
      }),
      placeholder('achievements', 'Achievements', {
        moduleKey: 'achievements',
        title: 'Achievements',
        description: 'Troféus e progresso sincronizados da PlayStation Network.',
        icon: LucideTrophy,
        capabilities: ['Troféus por jogo', 'Raridade e progresso', 'Conquistas recentes', 'Estatísticas de conclusão'],
      }),
      placeholder('automation', 'Automation', {
        moduleKey: 'automation',
        title: 'Automation',
        description: 'Automações baseadas em eventos do console, das sessões e dos troféus.',
        icon: LucideWorkflow,
        capabilities: ['Gatilhos e condições', 'Ações encadeadas', 'Histórico de execuções', 'Proteção contra loops'],
      }),
      placeholder('assistant', 'AI Assistant', {
        moduleKey: 'assistant',
        title: 'AI Assistant',
        description: 'Agente de IA que consulta e executa ações por ferramentas controladas.',
        icon: LucideBot,
        capabilities: ['Ferramentas registradas e auditadas', 'Aprovação de ações', 'Níveis de autonomia', 'Provedores configuráveis'],
      }),
      {
        path: 'settings',
        title: 'Settings · PlayStation Hub',
        loadComponent: () => import('./features/settings/settings').then((m) => m.Settings),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
