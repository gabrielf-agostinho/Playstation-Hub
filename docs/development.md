# Desenvolvimento, execução e compilação

## Ferramentas

| Ferramenta | Versão usada | Verificação |
| --- | --- | --- |
| .NET SDK | 10.0.1xx (`global.json`) | `dotnet --version` |
| Node.js / npm | 22+ / 10+ | `node -v` |
| Rust | estável (1.80+) | `cargo --version` |

No VS Code, os comandos deste guia estão disponíveis como tasks em `.vscode/tasks.json`
(`Ctrl+Shift+P` → **Tasks: Run Task**). `Ctrl+Shift+B` compila o backend e **Tasks: Run Test Task**
roda todos os testes. A task **Dev: backend + frontend** sobe o `dotnet watch` e o `ng serve` juntos.
Para depurar (F5), `.vscode/launch.json` oferece backend .NET, frontend no Chrome, o composto
**Full stack** e o shell Tauri (requer a extensão CodeLLDB).

Depois de clonar, ative os hooks do git (validam Conventional Commits; veja
[CONTRIBUTING.md](../CONTRIBUTING.md#conventional-commits)):

```bash
scripts/setup-git-hooks.sh
```

Ferramentas locais .NET (como `dotnet-ef`) estão em `dotnet-tools.json`:

```bash
dotnet tool restore
```

## Backend

```bash
dotnet build PlayStationHub.slnx
dotnet run --project src/backend/PlayStationHub.Api
```

O perfil de `launchSettings.json` usa:

- `PSHUB_HOME=.dev-data` (na raiz do repositório) — banco, logs e configuração de desenvolvimento
  ficam isolados dos dados reais do usuário.
- `PSHUB_WEB_ROOT` apontando para o build do Angular, se existir.

API em `http://127.0.0.1:5280`. Para outra porta: `PSHUB_PORT=5300 dotnet run --project …`.

### Migrations

```bash
dotnet ef migrations add <Nome> \
  -p src/backend/PlayStationHub.Infrastructure \
  -s src/backend/PlayStationHub.Infrastructure \
  -o Persistence/Migrations
```

As migrations são aplicadas automaticamente quando o backend inicia.

## Frontend

```bash
cd src/frontend/playstation-hub-ui
npm ci
npm start            # http://localhost:4200, com proxy de /api e /hubs para 127.0.0.1:5280
npm run build        # dist/playstation-hub-ui/browser
npm test             # Vitest
```

Com o backend rodando via `dotnet run`, o `ng serve` oferece recarga automática da interface.
Não exponha o `ng serve` na rede (`--host 0.0.0.0`): pelo proxy, todas as requisições chegariam ao
backend como locais.

## Desktop (Tauri)

### Dependências de sistema (Ubuntu)

```bash
sudo apt install build-essential curl wget file pkg-config libssl-dev libxdo-dev \
  libwebkit2gtk-4.1-dev libayatana-appindicator3-dev librsvg2-dev
curl --proto '=https' --tlsv1.2 -sSf https://sh.rustup.rs | sh
```

### Execução

```bash
cd src/desktop
npm ci
npx tauri dev        # compila e abre o app; antes publica o backend em artifacts/
npx tauri build      # pacotes .deb e AppImage
```

O `beforeDevCommand`/`beforeBuildCommand` chamam `scripts/build.sh --skip-desktop`, que publica o
backend autocontido em `artifacts/backend/linux-x64` (incluído no pacote como recurso `backend/`).

Para testar o shell com outro executável do backend: `PSHUB_BACKEND_PATH=/caminho/PlayStationHub.Api`.

## Compilação completa

```bash
scripts/build.sh                   # Angular + backend autocontido + pacotes desktop
scripts/build.sh --skip-desktop    # apenas Angular + backend (modo web)
```

Saídas:

| Artefato | Local |
| --- | --- |
| Backend autocontido (arquivo único, inclui o runtime .NET) + `wwwroot/` | `artifacts/backend/linux-x64/` |
| Pacotes desktop | `src/desktop/src-tauri/target/release/bundle/{deb,appimage}/` |

## Testes

```bash
scripts/test.sh                                              # tudo
dotnet test --solution PlayStationHub.slnx                   # .NET
dotnet test --project tests/PlayStationHub.IntegrationTests  # um projeto
(cd src/frontend/playstation-hub-ui && npm test)             # Angular
(cd src/desktop/src-tauri && cargo test)                     # Rust
```

| Suíte | Cobertura |
| --- | --- |
| `UnitTests` | Regras de domínio, política de senha, configurações de host, caminhos por SO, hashing, arquivo de configuração, certificado TLS |
| `IntegrationTests` | Pipeline real em servidor de teste com SQLite: autenticação, setup apenas local, troca de senha, sessão desktop, shutdown, persistência entre reinícios, validação, SignalR |
| `ArchitectureTests` | Direção das dependências entre camadas |
| Angular (Vitest) | Sessão, guards, preferências, tratamento de erros, formatação |
| Rust | Token, parsing HTTP |

Os testes .NET usam o Microsoft.Testing.Platform (configurado em `global.json`).

## Convenções

- Avisos do compilador são tratados como erros (`Directory.Build.props`).
- Versões de pacotes NuGet centralizadas em `Directory.Packages.props`.
- Logs estruturados com templates (`{Propriedade}`), nunca com interpolação.
- Toda operação assíncrona recebe `CancellationToken`.
