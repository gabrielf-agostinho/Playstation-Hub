# Arquitetura

## Visão geral

```
┌──────────────── Desktop (Tauri 2 / Rust) ────────────────┐
│ splash local ──► inicia backend ──► WebView navega p/ API │
│ supervisiona o processo · encerra com /api/system/shutdown│
└───────────────────────────┬───────────────────────────────┘
                            │ stdout: PSHUB_LOGS / PSHUB_READY
┌───────────────────────────▼──── Backend (.NET 10) ────────┐
│ Api ── REST /api/* · SignalR /hubs/events · arquivos SPA  │
│  └► Application (casos de uso, contratos)                 │
│       └► Domain (entidades, regras)                       │
│ Infrastructure (EF Core + SQLite, hashing, TLS, arquivos) │
└───────────────────────────────────────────────────────────┘
        ▲ navegador na rede local (cookie + senha)
```

Um **monólito modular**: um único processo, com módulos separados por projeto e dependências
verificadas por testes de arquitetura. Não há microserviços — nenhum requisito justifica o custo
operacional numa aplicação local de um único usuário.

## Camadas e regras de dependência

| Projeto | Responsabilidade | Pode depender de |
| --- | --- | --- |
| `Domain` | Entidades, invariantes, exceções de domínio | nada |
| `Application` | Casos de uso, DTOs, contratos (`I…Repository`, `IHubEventPublisher`, …) | Domain |
| `Infrastructure` | EF Core/SQLite, repositórios, PBKDF2, certificado TLS, arquivo de configuração, caminhos | Application, Domain |
| `Api` | Composição, endpoints, autenticação, SignalR, servir o frontend | todos acima |
| `Integrations.*` | Adaptadores para PS5, Chiaki-ng e PSN (fases 2–4); PSN em [psn-integration.md](psn-integration.md); protocolo do PS5 em [console-protocol.md](console-protocol.md), Chiaki-ng em [remote-play-chiaki.md](remote-play-chiaki.md) | Application, Domain |
| `AI.*` | Agente, ferramentas e políticas (fase 6) | ver `LayerDependencyTests` |

`tests/PlayStationHub.ArchitectureTests` verifica as referências declaradas nos `.csproj` (inclusive
de projetos ainda vazios) e os assemblies realmente usados pelo código compilado. Os projetos de
integração e IA existem apenas como estrutura; não contêm código até as respectivas fases.

### Decisões

- **Serviços de aplicação em vez de MediatR.** Casos de uso são classes simples injetadas nos
  endpoints. Um mediador acrescentaria indireção sem resolver um problema concreto hoje.
- **Repositórios finos no lugar de expor o `DbContext`.** Mantém EF Core fora de `Application`
  (verificado por teste). O `HubDbContext` implementa `IUnitOfWork`.
- **Minimal APIs** agrupadas por recurso em `Api/Endpoints`.
- **Configurações de host fora do banco.** Endereço, porta e HTTPS ficam em `config/hub.json`,
  pois são lidos antes de o servidor existir e precisam ser corrigíveis à mão se o hub ficar
  inacessível. Preferências do usuário ficam no SQLite.
- **Serilog** com arquivo JSON compacto (rotação diária, 14 dias) — o logging nativo não grava em
  arquivo.
- **Migrations aplicadas na inicialização**, seguidas de `PRAGMA journal_mode=WAL`.
- **`ModuleCatalog`** declara quais módulos existem nesta versão. A interface usa essa fonte para
  marcar seções como planejadas, em vez de exibir telas vazias que pareçam funcionais.

## Tempo real (SignalR)

Hub único em `/hubs/events` (requer sessão). Mensagens servidor → cliente:

| Mensagem | Quando |
| --- | --- |
| `PreferencesChanged` | preferências salvas por qualquer dispositivo |
| `HostSettingsChanged` | configurações de rede salvas |
| `ConsoleAdded` / `ConsoleUpdated` | console cadastrado ou editado (envia o console) |
| `ConsoleRemoved` | console removido (envia o id) |
| `ConsoleStatusChanged` | resultado de cada verificação de conectividade (envia o console com o estado) |
| `MonitoringSettingsChanged` | configurações de monitoramento salvas |
| `RemotePlaySessionChanged` | sessão de Remote Play iniciada, ativa, encerrada, com falha ou interrompida (envia a sessão) |
| `RemotePlaySettingsChanged` | configurações do Remote Play salvas |
| `PsnAccountChanged` | conta da PSN conectada, atualizada, marcada para reconexão ou desconectada (`null`) |
| `PsnSyncChanged` | progresso e resultado da sincronização com a PSN (biblioteca e troféus) |
| `GamesChanged` | a biblioteca de jogos mudou (cadastro, edição, sincronização) |
| `TrophiesChanged` | troféus sincronizados mudaram |
| `DiscoveryChanged` | a busca de consoles na rede começou, encontrou um console ou terminou (envia o estado completo da busca) |
| `ConnectedClientsChanged` | um cliente conecta ou desconecta |
| `ServerStopping` | o backend está encerrando |

`Application` publica eventos por `IHubEventPublisher`; a implementação SignalR fica na `Api`.
O cliente Angular reconecta automaticamente e, quando a política padrão do SignalR desiste, continua
tentando com espera exponencial (até 30 s). A cada reconexão, os consumidores recarregam o estado.

## Eventos de domínio

Módulos publicam fatos por `IDomainEventPublisher` (`Application`), que os entrega aos assinantes
registrados como `IDomainEventSubscriber<T>`. Uma falha num assinante é registrada e não afeta os
demais nem a operação que gerou o evento. Hoje existem `RemotePlaySessionStarted`,
`RemotePlaySessionEnded` e `TrophyEarned` (novo troféu detectado numa sincronização, exceto na primeira); o motor de automações (fase 5) é o primeiro assinante previsto.

## Frontend

Angular 22 com componentes standalone, signals e detecção de mudanças sem zone.js. Tailwind CSS 4
com tokens próprios em `styles.css`; ícones `@lucide/angular`; fonte Inter empacotada (sem CDN).

```
core/       API (HubApi), sessão e guards, SignalR, preferências
layout/     Shell: sidebar (desktop), barra inferior + folha "Mais" (mobile)
features/   dashboard, settings, auth (login/setup), module-placeholder
shared/     componentes visuais (status, frescor dos dados, toggle) e utilitários
```

Os indicadores do dashboard declaram o **frescor** do dado (`confirmado`, `estimado`,
`desatualizado`, `indisponível`). Valores obtidos por REST só são "confirmados" enquanto o canal em
tempo real está conectado.

## Desktop

O shell Tauri não reimplementa nada do backend; ele apenas gerencia o processo:

1. Mostra uma tela local de inicialização (`src/desktop/splash`).
2. Inicia `PlayStationHub.Api` com `PSHUB_DESKTOP_TOKEN` (32 bytes aleatórios por execução) e
   `PSHUB_PARENT_PID`. O backend lê e remove essas variáveis do próprio ambiente.
3. O backend escreve `PSHUB_LOGS <dir>` e `PSHUB_READY <url>` no stdout. Em modo desktop os logs
   legíveis vão para stderr, então stdout é só canal de controle. A URL é um endpoint HTTP de
   loopback em porta efêmera exclusivo da WebView — funciona mesmo se a rede usar HTTPS autoassinado.
4. O shell verifica `/api/health` e navega a WebView para `/api/auth/desktop?token=…`, que cria
   uma sessão local e redireciona para a interface.
5. Um supervisor detecta morte inesperada do backend e volta para a tela de erro, com detalhes e
   botão "Tentar novamente".
6. Ao fechar a janela — ou ao receber SIGTERM/SIGINT/SIGHUP (logout, desligamento, `kill`) — o shell
   chama `POST /api/system/shutdown` (com o token) e aguarda até 8 s; depois disso, finaliza o processo.

**Sem processos órfãos:** mesmo que o shell seja morto à força (sem chance de executar o passo 6), o
`ParentProcessWatchdog` do backend percebe o desaparecimento do processo pai em até ~2 s e encerra a
aplicação.

A WebView só recebe IPC na página local de inicialização; páginas servidas pelo backend não têm
acesso a comandos do Tauri.

## Segurança

Resumo — detalhes em [configuration.md](configuration.md#segurança):

- Usuário único; senha de administrador com PBKDF2-SHA256 (600 000 iterações, sal aleatório).
- A senha só pode ser definida pelo próprio computador (loopback **e** `Host` de loopback, o que
  bloqueia DNS rebinding).
- Sessões por cookie `HttpOnly`, `SameSite=Strict`, revalidadas a cada requisição: trocar a senha
  derruba as demais sessões; sessões desktop morrem com o processo que as emitiu e nunca valem fora
  do loopback.
- Autorização por padrão em toda a API (política de fallback); endpoints públicos são explícitos.
- Limite de tentativas no login/setup (10 por minuto por IP).
- Cabeçalhos de segurança (CSP, `X-Frame-Options`, `nosniff`, `Referrer-Policy`).
- Não é possível habilitar acesso pela rede sem senha de administrador definida.
