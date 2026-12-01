# PlayStation Hub

Central local e independente para gerenciar e integrar o PlayStation 5: estado do console, Remote Play,
biblioteca, troféus, automações e um agente de IA que executa ações por ferramentas controladas.

Funciona inteiramente na máquina do usuário, sem infraestrutura em nuvem, em duas modalidades que
compartilham a mesma aplicação Angular:

- **Desktop**: aplicativo Tauri 2 que inicia, monitora e encerra o backend .NET.
- **Web**: o backend serve a interface e pode ser acessado por outros dispositivos da rede local.

> **Estado atual: fase 3 (Remote Play) implementada, em revisão.** A fundação (backend, persistência,
> autenticação, tempo real, layout, configurações e shell desktop) está pronta, e o cadastro de consoles
> (manual ou pela descoberta na rede local), a verificação de conectividade e o monitoramento de estado
> o histórico de conexões, o pareamento (importado do Chiaki-ng) e o wake já funcionam, assim como o Remote
> Play: o hub detecta o Chiaki-ng, inicia e encerra sessões e mantém o histórico. Games, Achievements,
> Automation e AI Assistant ainda **não** existem no backend; a interface os identifica como "planejados".

## Requisitos

| Uso | Requisitos |
| --- | --- |
| Executar o pacote | Linux x64 (Ubuntu recomendado). Não é preciso instalar o runtime .NET. |
| Desenvolver backend | .NET SDK 10 |
| Desenvolver frontend | Node.js 22+ e npm |
| Compilar o desktop | Rust estável e dependências do Tauri (veja [docs/development.md](docs/development.md#desktop-tauri)) |

## Início rápido

```bash
# Compila a interface e publica o backend autocontido em artifacts/backend/linux-x64
scripts/build.sh --skip-desktop

# Modo web: abre em http://127.0.0.1:5280
artifacts/backend/linux-x64/PlayStationHub.Api
```

No primeiro acesso pelo próprio computador, o hub pede a definição da senha de administrador.

Aplicativo desktop (requer o toolchain do Tauri):

```bash
scripts/build.sh                     # gera .deb e AppImage em src/desktop/src-tauri/target/release/bundle
cd src/desktop && npx tauri dev      # ou execute em modo de desenvolvimento
```

## Testes

```bash
scripts/test.sh     # .NET (unitários, integração, arquitetura), Angular e Rust
```

## Documentação

- [Arquitetura e decisões](docs/architecture.md)
- [Desenvolvimento, execução e compilação](docs/development.md)
- [Configuração, caminhos e segurança](docs/configuration.md)
- [Como contribuir](CONTRIBUTING.md)

## Licença e marcas

Distribuído sob a [licença MIT](LICENSE.md).

Projeto não oficial, sem vínculo com a Sony Interactive Entertainment. "PlayStation" e "PS5" são
marcas registradas de seus respectivos titulares. O Chiaki-ng é uma dependência externa opcional,
executada como processo separado e distribuída sob sua própria licença (AGPL-3.0).

## Estrutura

```
src/backend/      Monólito modular .NET (Domain, Application, Infrastructure, Api, Integrations, AI)
src/frontend/     Aplicação Angular (web e desktop)
src/desktop/      Shell Tauri 2 (Rust) e tela de inicialização
tests/            Testes unitários, de integração e de arquitetura
deploy/           Unidade systemd (Linux) e notas para Windows
scripts/          build.sh e test.sh
docs/             Documentação
```
