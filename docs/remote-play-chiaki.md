# Remote Play com o Chiaki-ng

Resultado do spike [#10](https://github.com/gabrielf-agostinho/Playstation-Hub/issues/10): o que o
Chiaki-ng permite automatizar, o que não permite e como o hub o utiliza na fase 3.

> **Fonte e validação:** levantado no código-fonte do Chiaki-ng (branch `main`, versão 1.10.1 em
> `CMakeLists.txt`) e na documentação oficial (<https://chiaki-ng.github.io/chiaki-ng/>), em 30/11/2026.
> O Chiaki-ng não estava instalado na máquina de desenvolvimento; os comportamentos marcados com
> **(a confirmar)** dependem de uma instalação real.

## Executáveis e formas de instalação

| Instalação | Como executar | Observações |
| --- | --- | --- |
| Nativa (pacote ou compilação) | `chiaki` | o executável da interface chama-se `chiaki`; o nome exibido é "chiaki-ng" |
| Flatpak (Flathub) | `flatpak run io.github.streetpea.Chiaki4deck` | id `io.github.streetpea.Chiaki4deck`; configuração em `~/.var/app/io.github.streetpea.Chiaki4deck/config/Chiaki/` |
| AppImage | `./chiaki-ng.AppImage_x86_64` (nome do exemplo oficial) | arquivo avulso escolhido pelo usuário; o nome pode trazer a versão |
| CLI auxiliar | `chiaki-cli` | compilado por padrão (`CHIAKI_ENABLE_CLI=ON`); comandos `discover` e `wakeup` |

Nativa e AppImage usam `~/.config/Chiaki/Chiaki.conf`; o Flatpak usa o caminho próprio acima. O
formato desse arquivo está em [console-protocol.md](console-protocol.md#implementação-no-hub).

## Linha de comando da interface (`chiaki`)

O parser usa `ParseAsPositionalArguments`: **as opções precisam vir antes do comando**; depois dele
tudo é tratado como argumento posicional.

```
chiaki [opções] stream <nickname> <host>
chiaki [opções] list
chiaki                     # abre a interface normal
```

| Item | Uso |
| --- | --- |
| `stream <nickname> <host>` | conecta ao console; `nickname` identifica o registro salvo no Chiaki-ng (de onde vêm as chaves) e `host` é o IP |
| `list` | imprime os registros salvos, uma linha `Host: <nickname>` por console |
| `--profile <nome>` | usa o perfil de configuração `Chiaki-<nome>.conf` |
| `--fullscreen` / `--zoom` / `--stretch` | modo de tela; mutuamente exclusivos |
| `--passcode <4 caracteres>` | envia o código de acesso da conta PSN, se houver |
| `--registkey <chave>` / `--morning <base64>` | conectam sem registro salvo, passando as chaves na linha de comando |
| `--opengl` | troca o renderizador (persistente) |
| `--exit-app-on-stream-exit` | só tem efeito na interface normal, não no comando `stream` |
| `-h`, `--help` | ajuda |

Não existe `--version`: a opção é rejeitada como desconhecida.

### Saídas e códigos de retorno

| Situação | Saída | Código |
| --- | --- | --- |
| Sessão encerrada (janela fechada ou console desconectou) | — | `0` (fim normal do loop do Qt) **(a confirmar)** |
| `nickname` sem registro salvo | stdout: `No configuration found for '<nickname>'` | `1` |
| Opções de tela conflitantes, `--passcode` com tamanho errado, chave inválida | mensagem no stdout | `1` |
| Comando desconhecido ou argumentos faltando | ajuda no stderr | `1` |
| Falha ao iniciar SDL ou a biblioteca | stderr | `1` |

Falhas **durante** a sessão (console recusou, rede caiu) não geram código diferente de `0`: aparecem
como diálogo na janela e nos logs. Os logs da interface vão para o stderr (categorias do Qt) e há
logs por sessão no diretório de dados do aplicativo **(a confirmar)**.

## CLI auxiliar (`chiaki-cli`, também disponível como `chiaki discover|wakeup`)

| Comando | Opções | Resultado |
| --- | --- | --- |
| `discover` | `-h <host>`, `-t <segundos>` (padrão 2) | `0` e dados do console; `1` em timeout ou host ausente |
| `wakeup` | `-5` (PS5), `-h <host>`, `-r <regist key>` | envia o pacote de wake |

O hub **não usa** esses comandos: descoberta e wake já são feitos nativamente (fase 2), sem depender
do Chiaki-ng e sem expor a chave em linha de comando.

## Registro (pareamento)

O registro com o PS5 (PIN + ID da conta PSN) só pode ser feito **pela interface** do Chiaki-ng; não há
comando para isso. O resultado fica no `Chiaki.conf` (array `registered_hosts`), incluindo
`server_nickname`, que é o `nickname` exigido pelo comando `stream`.

## O que não é automatizável e alternativas

| Limitação | Alternativa adotada |
| --- | --- |
| Registro com o console exige a interface do Chiaki-ng | o hub orienta o usuário e importa o resultado (fase 2, #8) |
| Sem `--version` | Flatpak: `flatpak info`; AppImage: versão no nome do arquivo, quando houver; nativo: versão indisponível — a interface diz "versão não identificada" em vez de inventar |
| Sem código de saída para falhas durante a sessão | o hub registra o resultado como "encerrada" com a duração e anexa as últimas linhas de saída; "falhou" só quando o processo sai com código ≠ 0 ou termina em poucos segundos com erro na saída |
| O Chiaki-ng é uma aplicação gráfica | a sessão abre **no computador do hub** e exige uma sessão gráfica (`DISPLAY` ou `WAYLAND_DISPLAY`); o hub verifica isso antes de iniciar e explica quando não for possível (por exemplo, hub rodando como serviço sem tela) |
| Sem comando de encerramento | encerramento gracioso com `SIGTERM` (o Qt fecha a janela) e `SIGKILL` após o tempo limite |

## Decisões para a fase 3

- **Iniciar sessões pelo `nickname`** (`chiaki [opções] stream <nickname> <ip>`). As chaves continuam
  apenas no Chiaki-ng; passar `--registkey`/`--morning` as deixaria visíveis em `/proc/<pid>/cmdline`
  para outros usuários do computador.
- O console do hub é associado ao registro do Chiaki-ng pelo `server_mac`/`host-id` (já usado no
  pareamento) e o `nickname` é guardado nessa associação; antes de iniciar, o hub confirma com
  `chiaki list` que o registro ainda existe.
- O processo é filho do backend, com stdout/stderr capturados nos logs, encerrado junto com o hub e
  monitorado por um supervisor — a mesma abordagem do shell desktop com o backend.
- O adaptador fica atrás de um contrato em `Application` (`IRemotePlayLauncher`), para que um streaming
  integrado possa substituí-lo no futuro sem mudar casos de uso, API ou interface.

## Implementação no hub (fase 3)

- **Detecção (#11):** `chiaki` no `PATH` e em diretórios comuns; Flatpak por `flatpak info` (com
  `LC_ALL=C`, pois a saída é traduzida), de onde vem a versão; executável configurado (AppImage) validado
  como arquivo absoluto e executável **sem ser executado** — rodar um caminho arbitrário recebido pela API
  seria execução remota de código. A versão do AppImage vem do nome do arquivo, quando houver.
- **Associação e prontidão (#12):** o console corresponde ao registro do Chiaki-ng com o mesmo MAC
  (`server_mac` = `host-id`), lido do `Chiaki.conf` da instalação em uso (Flatpak ou não). Antes de
  iniciar, o hub exige: Chiaki-ng encontrado, sessão gráfica (`DISPLAY`/`WAYLAND_DISPLAY`), identificador
  do console e registro no Chiaki-ng; cada pendência tem uma mensagem com o que fazer.
- **Sessões (#13, #14):** uma por vez. O processo é filho do backend; stdout/stderr vão para o log do hub
  e as últimas linhas alimentam as mensagens de erro. Estados: iniciando → ativa (processo vivo após 5 s)
  → encerrada, falhou (código ≠ 0 ou saída antes de 5 s) ou interrompida. Encerrar envia `SIGTERM` à
  árvore de processos (o Flatpak executa o Chiaki-ng como neto) e `SIGKILL` após 5 s; o mesmo acontece
  quando o hub desliga, mesmo que o desligamento seja cancelado. Se o hub cair, o PID e o horário de início
  ficam gravados; na inicialização seguinte o processo é encerrado — só se ainda tiver a mesma identidade —
  e a sessão vira "interrompida".
- **Histórico e eventos (#15):** sessões persistidas com início, fim, duração, cliente, código de saída e
  erro; `RemotePlaySessionStarted`/`RemotePlaySessionEnded` são publicados como eventos de domínio.
- **Validado** com um cliente falso (script no lugar do AppImage): argumentos, ciclo de estados,
  encerramento gracioso, falha com mensagem traduzida, desligamento do hub e limpeza após `kill -9`.
  **Pendente:** validar com o Chiaki-ng real e um PS5 (janela, código de saída ao fim da sessão).

## Referências

- `gui/src/main.cpp`, `gui/src/host.cpp`, `gui/CMakeLists.txt`, `cli/src/main.c`, `cli/src/discover.c`
  e `CMakeLists.txt` em <https://github.com/streetpea/chiaki-ng>
- Automação: <https://chiaki-ng.github.io/chiaki-ng/setup/automation/>
- Instalação: <https://chiaki-ng.github.io/chiaki-ng/setup/installation/>
