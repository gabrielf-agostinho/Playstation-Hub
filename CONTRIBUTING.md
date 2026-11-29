# Contribuindo com o PlayStation Hub

Obrigado pelo interesse! Este guia explica como preparar o ambiente, quais regras o código segue e o
que esperamos de um pull request.

## Antes de começar

- **Procure ou abra uma issue** antes de trabalhar em algo maior que uma correção pequena. Assim
  combinamos a abordagem antes de você investir tempo.
- **Veja em que fase o projeto está.** O desenvolvimento segue fases incrementais (veja o
  [README](README.md)). Contribuições para módulos de fases futuras são bem-vindas, mas precisam
  ser discutidas antes, porque dependem da fundação das fases anteriores.
- **Vulnerabilidades de segurança não devem virar issue pública.** Reporte em privado pela aba
  **Security → Report a vulnerability** do repositório.

## Ambiente de desenvolvimento

Requisitos e comandos estão em [docs/development.md](docs/development.md). Resumo:

```bash
scripts/setup-git-hooks.sh          # valida mensagens de commit (obrigatório)
dotnet tool restore
(cd src/frontend/playstation-hub-ui && npm ci)
(cd src/desktop && npm ci)          # só para trabalhar no app desktop

dotnet run --project src/backend/PlayStationHub.Api    # API em :5280 (dados em .dev-data)
(cd src/frontend/playstation-hub-ui && npm start)      # interface em :4200
```

No VS Code, as mesmas ações estão em **Tasks: Run Task** e no painel **Executar e Depurar**.

## Princípios do projeto

Estas regras valem para todo o código e são o que mais pesa na revisão:

1. **Nada de funcionalidade falsa.** Não exiba dados inventados nem telas que pareçam funcionar sem
   implementação real. Se algo não está disponível, a interface diz isso.
2. **Não invente estado.** Indicadores sobre o console e as integrações devem declarar se o dado
   é confirmado, estimado, desatualizado ou indisponível.
3. **Funcionar offline.** O hub precisa continuar funcionando quando o PS5, a PSN ou o provedor de
   IA estiverem indisponíveis.
4. **Segurança desde o início.** Nunca registre nem armazene senhas, tokens ou chaves em texto puro.
   Nenhuma operação administrativa pode ficar sem autenticação.
5. **Simplicidade.** Prefira o código mais simples que resolva o problema. Não crie interfaces,
   camadas ou dependências sem uma necessidade concreta.

## Arquitetura

O backend é um monólito modular. As regras de dependência entre camadas são verificadas
automaticamente por `tests/PlayStationHub.ArchitectureTests`:

- `Domain` não depende de nada.
- `Application` depende só de `Domain` e não conhece EF Core, ASP.NET nem integrações concretas.
- Integrações externas ficam atrás de contratos definidos em `Application`.
- Endpoints não contêm regras de negócio; eles chamam serviços de aplicação.

Detalhes e decisões em [docs/architecture.md](docs/architecture.md).

## Convenções de código

**C#**
- Avisos são tratados como erros; o build precisa passar sem nenhum.
- Toda operação assíncrona recebe `CancellationToken`.
- Logs estruturados com templates (`"Console {ConsoleId} offline"`), nunca com interpolação.
- Não use `catch` genérico para esconder erros.
- Versões de pacotes NuGet vão em `Directory.Packages.props`.
- Mudanças no banco exigem migration (task **EF: nova migration**).

**Angular**
- Componentes standalone, signals e `ChangeDetectionStrategy.OnPush`.
- Estilos com Tailwind usando os tokens de `styles.css`; ícones de `@lucide/angular`.
- Textos da interface em português do Brasil.

**Rust**
- `cargo clippy --all-targets` sem avisos.

**Geral**
- Identificadores e comentários de código em inglês; documentação em português.
- Comente só o que não é evidente pelo código: o *porquê*, não o *o quê*.
- Antes de adicionar uma dependência, justifique no PR por que ela é necessária.

## Testes

Toda mudança de comportamento precisa de teste. Rode tudo antes de abrir o PR:

```bash
scripts/test.sh
```

| Onde testar | Quando |
| --- | --- |
| `tests/PlayStationHub.UnitTests` | Regras de domínio e lógica isolada |
| `tests/PlayStationHub.IntegrationTests` | Endpoints, autenticação, persistência e SignalR |
| `tests/PlayStationHub.ArchitectureTests` | Novos projetos precisam de uma regra de dependência |
| `*.spec.ts` (Vitest) | Serviços, guards e lógica de componentes |
| `cargo test` | Lógica do shell desktop |

## Commits e pull requests

### Conventional Commits

Todas as mensagens de commit seguem o padrão [Conventional Commits](https://www.conventionalcommits.org/pt-br/):

```
<tipo>(<escopo opcional>)!: <descrição>

[corpo opcional]

[rodapés opcionais]
```

| Tipo | Uso |
| --- | --- |
| `feat` | Nova funcionalidade |
| `fix` | Correção de bug |
| `docs` | Apenas documentação |
| `style` | Formatação, sem mudança de comportamento |
| `refactor` | Mudança de código que não corrige bug nem adiciona funcionalidade |
| `perf` | Melhoria de desempenho |
| `test` | Testes novos ou corrigidos |
| `build` | Build, empacotamento ou dependências |
| `ci` | Integração contínua |
| `chore` | Manutenção que não se encaixa nos demais |
| `revert` | Reversão de um commit anterior |

Regras verificadas automaticamente:

- tipo e escopo em minúsculas; o escopo aceita letras, números, `-`, `_`, `.` e `/`;
- `!` antes dos dois-pontos indica mudança incompatível (detalhe no rodapé `BREAKING CHANGE:`);
- um espaço após os dois-pontos, descrição sem ponto final e cabeçalho com até 100 caracteres;
- linha em branco entre o cabeçalho e o corpo.

Escopos sugeridos: `backend`, `frontend`, `desktop`, `api`, `domain`, `infra`, `console`,
`remote-play`, `psn`, `achievements`, `automation`, `ai`, `deps`, `docs`, `ci`.
Escreva a descrição no imperativo, em português: `feat(console): adiciona descoberta na rede local`.

### Validação

- **Localmente:** `scripts/setup-git-hooks.sh` ativa o hook `commit-msg` (em `.githooks/`), que
  recusa mensagens fora do padrão. Mensagens geradas pelo git (`Merge …`, `Revert "…"`,
  `fixup!`, `squash!`) são aceitas.
- **No GitHub:** o workflow `Commit messages` valida todos os commits e o título de cada pull request.
  Contornar o hook com `--no-verify` não evita essa verificação.

Para validar uma mensagem manualmente: `scripts/check-commit-message.sh <arquivo>`.

### Pull requests

- Crie um branch a partir de `main` com um nome descritivo (`feat/console-discovery`,
  `fix/signalr-reconnect`).
- O título do PR também segue Conventional Commits, pois vira a mensagem do squash.
- Mantenha o PR focado em um assunto. Refatorações não relacionadas vão em outro PR.

Checklist do PR:

- [ ] `scripts/test.sh` passa.
- [ ] Commits e título do PR seguem Conventional Commits.
- [ ] O build não gera avisos (.NET, Angular e Rust).
- [ ] Mudanças de comportamento têm testes.
- [ ] Mudanças visíveis incluem captura de tela (desktop e mobile, quando couber).
- [ ] Documentação atualizada, se o uso, a configuração ou a arquitetura mudaram.
- [ ] Nenhum segredo, banco de dados ou pasta `.dev-data` foi incluído.

## Licença

Ao contribuir, você concorda que sua contribuição será distribuída sob a
[licença MIT](LICENSE.md) do projeto.
