# Política de segurança

## Versões suportadas

O PlayStation Hub está em desenvolvimento inicial. Apenas a versão mais recente do branch `main`
recebe correções de segurança.

## Como reportar uma vulnerabilidade

**Não abra issues públicas para vulnerabilidades.** Use o relato privado do GitHub:
[Security → Report a vulnerability](https://github.com/gabrielf-agostinho/Playstation-Hub/security/advisories/new).

Inclua, se possível: descrição do problema, passos para reproduzir, versão afetada e o impacto
esperado. Você receberá uma resposta assim que o relato for analisado; correções são publicadas com
crédito a quem reportou, se desejar.

## Escopo

São especialmente relevantes: autenticação e sessões, acesso pela rede local, armazenamento de
credenciais (PSN, provedores de IA), execução de ações pelo agente de IA e o canal entre o shell
desktop e o backend. O modelo de segurança está descrito em
[docs/configuration.md](docs/configuration.md#segurança).
