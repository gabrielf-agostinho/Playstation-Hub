# Configuração, caminhos e segurança

## Onde os dados ficam

Os diretórios são resolvidos nesta ordem:

1. **`PSHUB_HOME`** definido → tudo dentro dele (`data/`, `config/`, `logs/`, `cache/`, `temp/`).
2. **Instalação portátil** → se existir um arquivo `.portable` na pasta do backend ou na pasta acima
   dela, essa pasta vira a raiz (estrutura `PlayStationHub/{backend,data,config,logs,…}`).
3. **Padrão do sistema operacional**:

| Tipo | Linux (XDG) | Windows |
| --- | --- | --- |
| Dados (banco, chaves, certificados) | `~/.local/share/playstation-hub` | `%LOCALAPPDATA%\PlayStationHub\data` |
| Configuração (`hub.json`) | `~/.config/playstation-hub` | `%LOCALAPPDATA%\PlayStationHub\config` |
| Logs | `~/.local/state/playstation-hub/logs` | `%LOCALAPPDATA%\PlayStationHub\logs` |
| Cache | `~/.cache/playstation-hub` | `%LOCALAPPDATA%\PlayStationHub\cache` |
| Temporários | `~/.cache/playstation-hub/tmp` | `%LOCALAPPDATA%\PlayStationHub\temp` |

As variáveis `XDG_DATA_HOME`, `XDG_CONFIG_HOME`, `XDG_STATE_HOME` e `XDG_CACHE_HOME` são respeitadas.
Como os dados ficam fora da pasta da aplicação, atualizar ou reinstalar não apaga nada.

Conteúdo de `data/`:

| Arquivo | Conteúdo |
| --- | --- |
| `playstation-hub.db` | Banco SQLite (preferências, credencial de administrador) |
| `keys/` | Chaves do ASP.NET Data Protection (assinam os cookies de sessão) |
| `certs/hub-tls.pfx` | Certificado autoassinado, criado quando HTTPS é ativado (permissão 600) |

Para backup manual nesta fase, copie `data/` e `config/` com o hub parado. Backup e restauração pela
interface estão previstos para a fase 7.

## Rede (`config/hub.json`)

Editável pela tela **Settings → Rede e acesso** ou à mão:

```json
{
  "listenAddress": "127.0.0.1",
  "port": 5280,
  "useHttps": false
}
```

| Campo | Padrão | Observação |
| --- | --- | --- |
| `listenAddress` | `127.0.0.1` | `0.0.0.0` aceita conexões de toda a rede local |
| `port` | `5280` | 1024–65535 |
| `useHttps` | `false` | Gera certificado autoassinado; navegadores alertam até que seja confiado |

Alterações exigem reiniciar o hub; a interface mostra os valores em execução e avisa quando diferem.
Se o arquivo for inválido, o backend não inicia e informa o caminho e o motivo. Corrija o arquivo ou
apague-o para voltar aos padrões.

Para acesso pela rede é preciso: definir a senha de administrador, escolher "Rede local" e liberar a
porta no firewall, se houver (ex.: `sudo ufw allow 5280/tcp`).

## Variáveis de ambiente

| Variável | Uso |
| --- | --- |
| `PSHUB_HOME` | Raiz única para dados, configuração, logs e cache |
| `PSHUB_LISTEN_ADDRESS`, `PSHUB_PORT` | Sobrepõem `hub.json` neste processo (sem gravar) |
| `PSHUB_WEB_ROOT` | Pasta do build Angular (padrão: `wwwroot/` ao lado do executável) |
| `PSHUB_BACKEND_PATH` | (shell desktop) executável do backend a usar |
| `PSHUB_DESKTOP_TOKEN`, `PSHUB_PARENT_PID` | Definidas pelo shell desktop; não configure à mão |

## Segurança

**Primeiro acesso.** Enquanto não há senha, a API só permite defini-la a partir do próprio
computador: o endereço de origem precisa ser de loopback e o cabeçalho `Host` também, o que impede
uma página maliciosa de usar DNS rebinding para configurar a senha. Dispositivos da rede veem apenas
uma mensagem pedindo a configuração local.

**Sessões.** Cookie `pshub.session` (`HttpOnly`, `SameSite=Strict`, `Secure` quando em HTTPS),
válido por 14 dias com renovação deslizante. Cada requisição revalida a sessão:

- sessões por senha carregam um carimbo de segurança que muda quando a senha é trocada, encerrando
  todas as outras sessões;
- sessões do desktop carregam o identificador do processo que as emitiu, deixam de valer quando o
  backend reinicia e só são aceitas a partir do loopback.

**Senhas.** PBKDF2-SHA256, 600 000 iterações, sal de 16 bytes, comparação em tempo constante.
Mínimo de 8 caracteres. Login e setup limitados a 10 tentativas por minuto por IP.

**Proteções gerais.** Toda a API exige autenticação, exceto `GET /api/health`,
`GET /api/auth/session`, login, setup, logout e os dois endpoints do desktop, que validam o token.
Respostas incluem CSP restritiva, `X-Frame-Options: DENY`, `nosniff` e `Referrer-Policy: no-referrer`.
Logs nunca registram senhas, tokens ou cookies.

**Limitação conhecida.** As chaves do Data Protection ficam em `data/keys` sem criptografia adicional,
protegidas apenas pelas permissões do usuário. Credenciais de serviços externos (PSN, provedores de
IA), previstas para as próximas fases, serão guardadas no cofre do sistema operacional (Secret
Service/libsecret no Linux, DPAPI no Windows), nunca em texto puro.

## Cofre de segredos

Credenciais (como o token de renovação da PSN) ficam no **cofre do sistema operacional** — no Linux, o
Secret Service (GNOME Keyring, KWallet), acessado pela `libsecret`. Quando o cofre não está disponível
(servidor sem sessão gráfica, `libsecret` ausente), o hub usa um **arquivo cifrado** em
`<dados>/secrets.json` (permissão `0600`, cifrado com as chaves de Data Protection do hub) e avisa na tela
da PSN. Esse fallback é mais fraco: quem ler o arquivo **e** o diretório de chaves consegue decifrá-lo.

Para usar o arquivo mesmo com cofre disponível, defina a variável de ambiente `Secrets__Store=file`.
