# Integração com a PlayStation Network

Resultado do spike [#17](https://github.com/gabrielf-agostinho/Playstation-Hub/issues/17). A Sony não
oferece API pública para dados de conta; este documento compara as alternativas comunitárias, define o
fluxo de autenticação **sem a senha da PSN** e registra as decisões da fase 4.

> **Fonte e validação:** levantado na documentação e no código-fonte das bibliotecas abaixo em
> 01/12/2026. Nenhum endpoint foi chamado contra a PSN real durante o spike; diferenças encontradas na
> primeira conexão real devem ser corrigidas aqui primeiro.

## Riscos — leia antes de conectar uma conta

- **Não oficial.** Os endpoints são os usados pelo aplicativo oficial da PlayStation e foram descobertos
  por engenharia reversa. A Sony pode alterá-los sem aviso; a integração pode parar de funcionar.
- **Termos de uso.** O uso não é autorizado pela Sony. O PSNAWP avisa: *"Excessive use of API may lead to
  your PSN account being temporarily or permanently banned."* O hub reduz o risco com poucas requisições
  (limite próprio, sincronização espaçada), mas **não o elimina**. A interface exige que o usuário
  confirme que entendeu isso antes de conectar.
- **O NPSSO equivale à senha enquanto é válido.** O hub o usa uma única vez e o descarta; ele nunca é
  gravado nem registrado em log.

## Comparativo

| Opção | Linguagem | Licença | Manutenção (01/12/2026) | Limite de uso documentado | Observações |
| --- | --- | --- | --- | --- | --- |
| [psn-api](https://github.com/achievements-app/psn-api) | JavaScript | MIT | ativa — v2.18.1 em 15/08/2026 | nenhum | melhor documentação dos endpoints; serve de referência |
| [PSNAWP](https://github.com/isFakeAccount/psnawp) | Python | MIT | ativa — v3.1.0 em 25/10/2026 (desenvolvimento migrou para o Codeberg; o GitHub é espelho) | limita-se a **300 req / 15 min** | aviso explícito de risco de banimento |
| Biblioteca .NET | — | — | nenhuma mantida encontrada | — | — |
| API oficial | — | — | não existe para dados de conta | — | — |

**Decisão:** implementar no hub (`PlayStationHub.Integrations.Psn`) um **cliente HTTP mínimo** com os
poucos endpoints necessários, usando o psn-api como referência. Executar Node ou Python ao lado do hub
acrescentaria um runtime inteiro para algumas chamadas HTTP.

## Autenticação sem a senha

```
usuário (navegador)                hub                                   Sony
  login em playstation.com
  abre /api/v1/ssocookie  ──► copia { "npsso": "…64 caracteres…" }
                         ──► cola o NPSSO no hub
                                    GET  /authorize (Cookie: npsso=…) ──►  302 Location: …?code=…
                                    POST /token  (code)               ──►  access + refresh token
                                    descarta o NPSSO
                                    guarda o refresh token no cofre (#18)
                                    POST /token (refresh) quando o access token expira
```

| Passo | Requisição |
| --- | --- |
| NPSSO | o usuário, logado em <https://www.playstation.com>, abre <https://ca.account.sony.com/api/v1/ssocookie> |
| Código | `GET https://ca.account.sony.com/api/authz/v3/oauth/authorize?access_type=offline&client_id=09515159-7237-4370-9b40-3806e67c0891&redirect_uri=com.scee.psxandroid.scecompcall://redirect&response_type=code&scope=psn:mobile.v2.core psn:clientapp` com `Cookie: npsso=<npsso>` e **sem seguir redirecionamentos**; o código vem no `Location` (`?code=`) |
| Tokens | `POST https://ca.account.sony.com/api/authz/v3/oauth/token`, `application/x-www-form-urlencoded`, `Authorization: Basic <credencial pública do app oficial>`; corpo `code`, `redirect_uri`, `grant_type=authorization_code`, `token_format=jwt` |
| Renovação | mesmo endpoint; corpo `refresh_token`, `grant_type=refresh_token`, `token_format=jwt`, `scope=psn:mobile.v2.core psn:clientapp` |

Validade: o *access token* dura algumas horas; o *refresh token* (e o próprio NPSSO), cerca de **2
meses**. Quando o refresh expira, o hub mostra "reconecte a conta" e pede um novo NPSSO — não há como
renovar sem o usuário.

## Endpoints usados

Todos com `Authorization: Bearer <access token>`; `me` identifica a própria conta.

| Dado | Requisição |
| --- | --- |
| Perfil (nome, avatar) | `GET https://m.np.playstation.com/api/userProfile/v1/internal/users/me/profiles` |
| Nível de troféus | `GET https://m.np.playstation.com/api/trophy/v1/users/me/trophySummary` → `trophyLevel`, `progress`, `tier`, `earnedTrophies` |
| Jogos e tempo de jogo | `GET https://m.np.playstation.com/api/gamelist/v2/users/me/titles?categories=ps4_game,ps5_native_game&limit=&offset=` → `titleId`, `name`, `imageUrl`, `category`, `playCount`, `firstPlayedDateTime`, `lastPlayedDateTime`, `playDuration` (ISO 8601, ex.: `PT228H56M33S`) |
| Jogos com troféus | `GET https://m.np.playstation.com/api/trophy/v1/users/me/trophyTitles?limit=&offset=` → `npCommunicationId`, `npServiceName` (`trophy`/`trophy2`), `trophyTitleName`, `trophyTitleIconUrl`, `trophyTitlePlatform`, `progress`, `definedTrophies`, `earnedTrophies`, `lastUpdatedDateTime` |
| Troféus do jogo | `GET https://m.np.playstation.com/api/trophy/v1/npCommunicationIds/{id}/trophyGroups/all/trophies?npServiceName=…` → nome, descrição, ícone, tipo |
| Troféus obtidos | `GET https://m.np.playstation.com/api/trophy/v1/users/me/npCommunicationIds/{id}/trophyGroups/all/trophies?npServiceName=…` → `earned`, `earnedDateTime`, `trophyEarnedRate` (texto), `trophyRare` |

Os troféus de um jogo vêm de duas chamadas unidas por `trophyId`: a primeira descreve, a segunda diz o
que foi obtido. `npServiceName` vem de cada item de `trophyTitles`.

## Limites de uso e falhas

- **Limite próprio** bem abaixo do documentado pelo PSNAWP: no máximo **60 requisições a cada 15
  minutos**, por um limitador único para toda a integração. Uma sincronização que excede o limite pausa e
  continua depois, em vez de insistir.
- **Sincronização incremental:** jogos com troféus só são detalhados quando `lastUpdatedDateTime` mudou
  desde a última sincronização.
- **Sincronização periódica espaçada** (padrão: a cada 6 horas, configurável) e sob demanda.
- **Falhas:** `401` → renova o token uma vez; se a renovação falhar, a conta fica "reconexão necessária".
  `429` ou `5xx` → para a sincronização, registra e tenta de novo na próxima janela. Falhas num jogo não
  impedem os demais (falha parcial reportada).
- **PSN indisponível não afeta o hub:** os dados já sincronizados continuam visíveis, marcados como
  desatualizados; console, Remote Play e biblioteca manual funcionam normalmente.

## Armazenamento

- **Refresh token:** cofre do sistema operacional (#18). Nunca no banco nem em logs.
- **Access token:** apenas em memória.
- **NPSSO:** nunca armazenado.
- **Dados sincronizados** (perfil, jogos, troféus): SQLite, com a data da última sincronização para
  indicar frescor; imagens em cache local.

## Implementação no hub (fase 4)

- **Conta (#19):** conexão em Settings com confirmação explícita dos riscos; o NPSSO é trocado e
  descartado; o token de renovação vai para o cofre (#18) e é substituído quando a PSN o rotaciona; o
  token de acesso fica só em memória. Se a renovação for recusada, a conta fica "reconexão necessária" e
  os dados já sincronizados continuam disponíveis. Avatar e capas passam pelo cache local de imagens
  (apenas HTTPS de `*.playstation.com`/`*.playstation.net`, até 5 MB).
- **Biblioteca (#21):** `gamelist` paginado (100 por página). Mesclagem: pelo identificador do título;
  sem identificador, pelo nome normalizado apenas quando há **uma** correspondência. Entradas manuais
  mantêm nome, plataforma e categoria; as da PSN seguem a PSN. Itens com identificador desconhecido são
  ignorados e listados como problemas (sincronização "parcial").
- **Tempo de jogo e histórico (#22):** tempo total, partidas e datas vêm da PSN; o aumento do tempo entre
  sincronizações vira uma entrada do histórico (origem PSN, sem horário de início). O jogo que o console
  informa via DDP (`running-app-titleid`) abre e fecha sessões observadas (origem Console, ou Remote Play
  quando há uma sessão de Remote Play do hub naquele console); a sessão termina na última verificação que
  ainda viu o jogo. Sessões também podem ser registradas manualmente.
- **Troféus (#23):** `trophyTitles` (200 por página) e, para cada jogo cuja lista mudou
  (`lastUpdatedDateTime`), as duas chamadas de troféus. Cada jogo é salvo separadamente: ao atingir o
  limite de requisições a sincronização fica "pausada" e continua quando a janela libera, sem refazer o
  que já foi lido. Troféus ocultos não obtidos não revelam nome, descrição nem ícone. Ícones dos troféus
  são baixados sob demanda. `TrophyEarned` é publicado para cada troféu novo — exceto na primeira
  sincronização, para não anunciar todo o histórico.
- **Sincronização:** sob demanda ou periódica (padrão 6 h, de 1 a 48 h, também com ninguém conectado),
  uma por vez, com progresso via SignalR.
- **Pendente:** validar todos os endpoints e formatos com uma conta real (nada foi chamado contra a PSN).

## Referências

- psn-api: <https://psn-api.achievements.app/> e código em <https://github.com/achievements-app/psn-api/tree/main/src>
- PSNAWP: <https://psnawp.readthedocs.io/>
- Documentação comunitária de troféus citada pelo PSNAWP: <https://github.com/andshrew/PlayStation-Trophies>
