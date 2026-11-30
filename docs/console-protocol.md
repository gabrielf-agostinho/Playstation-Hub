# Protocolos de descoberta e estado do PS5

Resultado do spike [#2](https://github.com/gabrielf-agostinho/Playstation-Hub/issues/2). Este
documento descreve o que o hub consegue saber sobre o PS5 pela rede local, o que **não** consegue, e
as decisões que orientam as issues #3 a #8.

> **Situação da validação:** o formato abaixo vem do protocolo usado pelo Remote Play e documentado
> pelas implementações abertas (Chiaki/Chiaki-ng, pyremoteplay). Na data do spike (29/11/2026) uma
> sonda enviada na rede de desenvolvimento (`192.168.1.0/24`, portas 9302 e 987) não recebeu
> resposta — não havia PS5 acessível. Antes de fechar a fase 2, as respostas precisam ser
> confirmadas com um console real; diferenças encontradas devem ser corrigidas aqui primeiro.

## Device Discovery Protocol (DDP)

Protocolo de texto sobre **UDP**, no formato de linhas `chave:valor` parecido com HTTP. É o mesmo
mecanismo que o app oficial de Remote Play usa para listar consoles.

| Item | PS5 | PS4 (referência) |
| --- | --- | --- |
| Porta UDP do console | **9302** | 987 |
| Versão do protocolo | `00030010` | `00020020` |
| Transporte | IPv4, unicast ou broadcast | idem |

### Busca (`SRCH`)

Enviada para o IP do console (verificação) ou para o broadcast da sub-rede (descoberta):

```
SRCH * HTTP/1.1
device-discovery-protocol-version:00030010
```

Cada linha termina em `\n`. O console responde para a porta de origem do pacote.

### Resposta

```
HTTP/1.1 200 Ok
host-id:1A2B3C4D5E6F
host-type:PS5
host-name:PS5-123
host-request-port:997
device-discovery-protocol-version:00030010
system-version:09604010
```

| Campo | Significado | Uso no hub |
| --- | --- | --- |
| Linha de status | `200 Ok` = ligado; `620 Server Standby` = em repouso | estado do console |
| `host-id` | identificador do console (12 dígitos hexadecimais) | identificação estável — o IP pode mudar por DHCP |
| `host-type` | `PS5` ou `PS4` | filtrar consoles suportados |
| `host-name` | nome configurado no console | nome sugerido no cadastro |
| `host-request-port` | porta de serviço do console | informativo |
| `system-version` | versão do firmware | informativo |
| `running-app-titleid`, `running-app-name` | jogo em execução (só quando ligado e com app aberto) | "última atividade" — tratado como opcional |

Campos desconhecidos devem ser ignorados; campos ausentes não podem ser inventados.

### Despertar (`WAKEUP`)

```
WAKEUP * HTTP/1.1
client-type:vr
auth-type:R
model:w
app-type:r
user-credential:<credencial>
device-discovery-protocol-version:00030010
```

Enviado em unicast para a porta 9302. O console **não responde** ao `WAKEUP`; o resultado só pode
ser confirmado por buscas seguintes até a resposta mudar para `200 Ok` (ou o tempo esgotar).

`user-credential` é derivada da chave de registro do Remote Play (`rp_regist_key`, 16 bytes), obtida no
**pareamento**. Conforme o Chiaki-ng (`gui/src/discoverymanager.cpp`), a chave contém **texto ASCII
hexadecimal** completado com bytes nulos: o texto até o primeiro nulo (no máximo 8 caracteres) é lido
como número hexadecimal de 64 bits e enviado **em decimal**. O datagrama inclui o nulo final da string C.
Sem pareamento não há wake.

## O que é confirmável

| Estado do hub | Evidência necessária |
| --- | --- |
| **Online** | resposta DDP `200` recebida dentro da janela de validade |
| **Em repouso** | resposta DDP `620` recebida dentro da janela de validade |
| **Offline** | nenhuma resposta DDP após todas as tentativas — significa apenas "não respondeu", ver abaixo |
| **Desconhecido** | nenhuma verificação ainda |
| **Desatualizado** | a última evidência expirou (ex.: sem clientes, verificações pausadas) |

Pontos importantes:

- **"Não respondeu" não é "desligado".** O PS5 em repouso só responde se *Configurações → Sistema →
  Economia de energia → Recursos disponíveis no modo de repouso → Permanecer conectado à
  internet* estiver ativado. Com a opção desativada, um console em repouso e um console desligado
  (ou fora da rede) são indistinguíveis. A interface deve dizer "sem resposta na rede", nunca
  "desligado".
- **Acessibilidade de rede ≠ estado do console.** O hub registra separadamente se o endereço
  respondeu (rede) e o que a resposta diz (estado). Um ping ICMP ou uma porta TCP aberta provaria
  apenas que *algo* está no IP — o DDP é a única fonte do estado.
- **UDP perde pacotes.** Uma verificação envia algumas tentativas (ex.: 3 × 1 s) antes de
  concluir "sem resposta".
- **Identidade.** Um IP pode passar a ser de outro aparelho; quando o cadastro tem `host-id`, a
  resposta só é aceita se o `host-id` coincidir.

## Riscos e limitações

| Situação | Efeito | Mitigação |
| --- | --- | --- |
| Firewall do computador do hub bloqueando UDP de entrada | nenhuma resposta chega | documentar; a mensagem de erro sugere verificar o firewall |
| Console em outra VLAN/sub-rede | broadcast não atravessa o roteador | verificação e wake por unicast continuam funcionando com cadastro manual do IP |
| Isolamento de clientes no Wi-Fi (AP isolation) | hub e console não se veem | documentar |
| IPv6 | DDP é usado apenas sobre IPv4 | cadastro aceita só IPv4 nesta fase |
| Várias interfaces de rede no hub (ex.: Ethernet + Wi-Fi + Docker) | broadcast pela interface errada | a descoberta envia para o broadcast de cada interface IPv4 ativa |
| IP muda por DHCP | verificações falham | `host-id` permite reencontrar o console pela descoberta; recomendar reserva de DHCP |
| Mudanças futuras de firmware | formato pode mudar | parser tolerante; campos desconhecidos ignorados; testes com respostas gravadas |

## Pareamento

O pareamento (registro do Remote Play) troca o **PIN de 8 dígitos** mostrado no console e o
**ID da conta PSN** por chaves (`RP-RegistKey`, `RP-Key`) num protocolo próprio e criptografado
sobre TCP. Essas chaves são necessárias para o wake (fase 2) e para o Remote Play (fase 3).

Opções avaliadas para a issue #8:

1. **Implementar o registro no hub.** Controle total, mas reproduz criptografia não documentada
   oficialmente; alto custo de manutenção e de teste sem hardware.
2. **Reaproveitar o pareamento do Chiaki-ng.** O Chiaki-ng (usado na fase 3) já faz o registro e
   guarda as chaves no próprio arquivo de configuração; o hub importaria esses dados.
3. **Entrada manual das chaves** obtidas por outra ferramenta — útil como alternativa, ruim como
   fluxo principal.

**Decisão:** nenhuma biblioteca .NET mantida implementa DDP ou registro; o **DDP será implementado
no hub** (`PlayStationHub.Integrations.PlayStation`), por ser um protocolo de texto pequeno e
testável com respostas simuladas. Para o **pareamento**, foi escolhida a **opção 2** (decisão de
30/11/2026, registrada na issue #8): o hub importa as chaves geradas pelo pareamento do Chiaki-ng e
as guarda cifradas no banco. O formato do arquivo de configuração do Chiaki-ng será confirmado na
investigação #10.

## Referências

- Chiaki-ng — `lib/src/discovery.c` e `lib/src/regist.c`: <https://github.com/streetpea/chiaki-ng>
- pyremoteplay — `pyremoteplay/ddp.py`: <https://github.com/ktnrg45/pyremoteplay>

## Implementação no hub

- **Descoberta (#3):** `SRCH` para o broadcast de cada interface IPv4 ativa e para `255.255.255.255`,
  repetido 3 vezes numa janela de 6 s. Um console que responde por mais de uma interface aparece uma
  vez (deduplicado por `host-id`).
- **Verificação (#4):** `SRCH` em unicast para o IP cadastrado (até 3 tentativas de 1 s). Só conta a
  resposta vinda daquele IP. Se o console não responder, um ping ICMP diz se *algo* responde no
  endereço; se o processo não tiver permissão para ICMP, a acessibilidade fica "não determinada".
- **Estado (#5):**

  | Evidência | Rede | Estado |
  | --- | --- | --- |
  | DDP `200` com o `host-id` esperado | acessível | Online |
  | DDP `620` com o `host-id` esperado | acessível | Em repouso |
  | DDP com outro `host-id` | acessível | Desconhecido (alerta de identidade) |
  | sem DDP, ping respondido | acessível | Desconhecido |
  | sem DDP, ping sem resposta | inacessível | Offline ("Sem resposta") |
  | sem DDP, ping indisponível | não determinada | Desconhecido |
  | última verificação mais antiga que a janela de validade | — | Desatualizado |

  A janela de validade é o dobro do intervalo de monitoramento, com mínimo de 60 s. Alterar o IP ou o
  `host-id` de um console descarta a evidência anterior.
- **Histórico (#7):** cada verificação e cada transição ficam em `ConnectionEvents` (horários em ticks
  UTC, pois o SQLite não ordena `DateTimeOffset`). Transições comparam com o último estado *observado*:
  uma evidência que só expirou e foi renovada com o mesmo resultado não é uma mudança. A listagem
  mostra só transições por padrão (`includeChecks=true` inclui as verificações). Retenção configurável
  de 1 a 365 dias (padrão 30), aplicada a cada hora.
- **Pareamento (#8):** o hub lê a configuração do Chiaki-ng (QSettings, organização e aplicação
  `Chiaki`): `~/.config/Chiaki/Chiaki.conf` ou, no Flatpak,
  `~/.var/app/io.github.streetpea.Chiaki4deck/config/Chiaki/Chiaki.conf`; também aceita o arquivo
  enviado pela interface. Cada item do array `registered_hosts` traz `server_nickname`, `target`
  (PS5 a partir de 1 000 000), `server_mac` (6 bytes, igual ao `host-id` da descoberta), `rp_regist_key`
  e `rp_key` (16 bytes cada, `@ByteArray(...)`) e `rp_key_type`. As chaves são cifradas com ASP.NET Core
  Data Protection (anel de chaves no diretório de dados, fora do banco) e nunca saem do backend; a
  migração para o cofre do sistema operacional é a issue #18. No Windows o QSettings usa o registro, ainda
  não suportado (fase 8). **Pendente:** validar o leitor com um `Chiaki.conf` real gerado pelo Chiaki-ng —
  os testes usam arquivos escritos conforme as regras de escape do Qt.
- **Wake (#6):** exige pareamento; se o console já está Online, nada é enviado. O hub envia `WAKEUP`,
  aguarda 1 s e verifica o estado, repetindo até o console responder `200` com o `host-id` esperado ou
  até 25 s (os mesmos tempos do Chiaki-ng). Resultado: despertado, já ligado, tempo esgotado ou falha;
  pedido e resultado ficam no histórico. Um segundo pedido simultâneo para o mesmo console recebe `409`.
- **Atividade (#9):** quando o console responde `200` com `running-app-name`/`running-app-titleid`,
  o título fica registrado como em execução; ao deixar de ser informado, ele permanece como "última
  atividade" com o horário em que foi visto. No dashboard essa informação é marcada como *estimada*,
  porque o hub só vê o título nos momentos em que verifica.
- **Monitoramento periódico:** intervalo configurável (15 s a 1 h, padrão 30 s); só roda enquanto há
  algum cliente conectado ao canal em tempo real. Sem clientes, nada é verificado e o estado expira.
