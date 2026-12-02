# Progresso — x32-web-mixer

> Estado compartilhado entre sessoes. Nao edite a mao durante uma sessao de dev:
> use `bash ~/.claude/skills/prd/reference/progress.sh`, que serializa o acesso.
> Regras completas: ~/.claude/skills/prd/reference/contract.md, secao 6.

## Historias
| ID | Titulo | Status | Sessao | Inicio | Fim | Onde |
|----|--------|--------|--------|--------|-----|------|
| H-001 | Nucleo OSC e dominio | concluida | s-h001 | 2026-12-02T01:26Z | 2026-12-02T01:31Z | wt:story/h-001 |
| H-002 | Storage JSON conexoes | concluida | s-h002 | 2026-12-02T01:26Z | 2026-12-02T01:31Z | wt:story/h-002 |
| H-003 | Frontend Canvas e controles | concluida | s-h003 | 2026-12-02T01:26Z | 2026-12-02T01:31Z | wt:story/h-003 |
| H-004 | Implementar servidor ASP.NET Core, Modo Simulador X32, Hub SignalR e API de conexoes | pendente | — | — | — | — |
| H-005 | Implementar driver UDP OSC real para X32/M32 com /info, carga /node, /xremote e reconexao | pendente | — | — | — | — |
| H-006 | Integrar SignalR no frontend e entregar mesa de 32 canais + Master L/R fixo | pendente | — | — | — | — |
| H-007 | Integrar driver UDP X32 real no servidor com persistencia automatica e recuperacao de queda | pendente | — | — | — | — |
| H-008 | Implementar barra superior (CLEAR SOLO, status, alerta de queda) e modal de conexao | pendente | — | — | — | — |
| H-009 | Implementar edicao inline de nome de canal (ASCII 12 chars) com fallback e sincronia | pendente | — | — | — | — |
| H-010 | Finalizar empacotamento Single-App ASP.NET Core e validacao E2E multi-cliente | pendente | — | — | — | — |

## Validacao
> PENDENTE: comandos ainda nao detectados (contrato, secao 7).

## Log
- 2026-12-02T01:14Z — INDEX — semeado — 10 historias pendentes de prd.md (iteracao 2) | validacao: pendente (projeto greenfield) | arquivos: progress.md, stories/INDEX.md
- 2026-12-02T01:26Z — H-001 — em-andamento — iniciada (sessao s-h001, wt:story/h-001)
- 2026-12-02T01:26Z — H-002 — em-andamento — iniciada (sessao s-h002, wt:story/h-002)
- 2026-12-02T01:26Z — H-003 — em-andamento — iniciada (sessao s-h003, wt:story/h-003)
- 2026-12-02T01:31Z — H-001 — concluida — X32Mixer.Protocol com codec OSC, blobs meters, /node, curva 1024 passos e IConsoleTransport | validacao: dotnet build ok, dotnet test 28/28 ok | arquivos: src/X32Mixer.Protocol, tests/X32Mixer.Protocol.Tests
- 2026-12-02T01:31Z — H-002 — concluida — X32Mixer.Storage com JsonConnectionStore atomico thread-safe | validacao: dotnet test 5/5 ok | arquivos: src/X32Mixer.Storage, tests/X32Mixer.Storage.Tests
- 2026-12-02T01:31Z — H-003 — concluida — Frontend Vite+React+TS com Canvas VU 60fps fora do estado React, VerticalFader e PanSlider | validacao: npm test 11/11 ok, typecheck ok, build ok | arquivos: frontend/src
