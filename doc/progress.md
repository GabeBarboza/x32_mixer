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
| H-004 | Server Simulador SignalR | concluida | s-h004 | 2026-12-02T01:51Z | 2026-12-02T01:58Z | wt:story/h-004 |
| H-005 | Driver UDP X32 Real | concluida | s-h005 | 2026-12-02T01:51Z | 2026-12-02T01:58Z | wt:story/h-005 |
| H-006 | Mesa 32ch e Master SignalR | concluida | s-h006 | 2026-12-02T02:15Z | 2026-12-02T02:29Z | wt:story/h-006 |
| H-007 | Integrar Driver Real no Server | concluida | s-h007 | 2026-12-02T02:15Z | 2026-12-02T02:29Z | wt:story/h-007 |
| H-008 | TopBar ClearSolo e Modal Conexao | concluida | s-h008 | 2026-12-02T02:30Z | 2026-12-02T02:34Z | wt:story/h-008 |
| H-009 | Edicao Inline Nome Canal | concluida | s-h009 | 2026-12-02T02:30Z | 2026-12-02T02:34Z | wt:story/h-009 |
| H-010 | Single-App e Validacao E2E | concluida | s-h010 | 2026-12-02T02:35Z | 2026-12-02T02:38Z | wt:story/h-010 |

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
- 2026-12-02T01:51Z — H-004 — em-andamento — iniciada (sessao s-h004, wt:story/h-004)
- 2026-12-02T01:51Z — H-005 — em-andamento — iniciada (sessao s-h005, wt:story/h-005)
- 2026-12-02T01:58Z — H-004 — concluida — X32Mixer.Server com SimulatorX32Transport, MixerSessionManager, MixerHub e API /api/connections | validacao: dotnet build ok, Server.Tests 5/5 ok | arquivos: src/X32Mixer.Server, tests/X32Mixer.Server.Tests
- 2026-12-02T01:58Z — H-005 — concluida — X32Mixer.OscClient com RealX32Transport UDP, /info, /node 3ms, /xremote, /meters e watchdog | validacao: OscClient.Tests 5/5 ok | arquivos: src/X32Mixer.OscClient, tests/X32Mixer.OscClient.Tests
- 2026-12-02T02:15Z — H-006 — em-andamento — iniciada (sessao s-h006, wt:story/h-006)
- 2026-12-02T02:15Z — H-007 — em-andamento — iniciada (sessao s-h007, wt:story/h-007)
- 2026-12-02T02:29Z — H-006 — concluida — Frontend SignalR, mixerStore, ChannelStrip 32ch, bancos 1-16/17-32/Todos e Master L/R fixo | validacao: npm test 14/14 ok, typecheck ok, build ok | arquivos: frontend/src
- 2026-12-02T02:29Z — H-007 — concluida — RealX32Transport integrado no X32Mixer.Server com upsert connections.json e testes E2E | validacao: dotnet test X32Mixer.sln 48/48 ok | arquivos: src/X32Mixer.Server, src/X32Mixer.OscClient, tests/X32Mixer.Server.Tests
- 2026-12-02T02:30Z — H-008 — em-andamento — iniciada (sessao s-h008, wt:story/h-008)
- 2026-12-02T02:30Z — H-009 — em-andamento — iniciada (sessao s-h009, wt:story/h-009)
- 2026-12-02T02:34Z — H-008 — concluida — TopBar com CLEAR SOLO, ConnectionBanner e ConnectionModal | validacao: npm test 19/19 ok, typecheck ok, build ok | arquivos: frontend/src
- 2026-12-02T02:34Z — H-009 — concluida — EditableChannelName inline ASCII 12 chars com fallback CH N | validacao: npm test 19/19 ok, typecheck ok, build ok | arquivos: frontend/src
- 2026-12-02T02:35Z — H-010 — em-andamento — iniciada (sessao s-h010, wt:story/h-010)
- 2026-12-02T02:38Z — H-010 — concluida — Single-App ASP.NET Core (wwwroot/ + MapFallbackToFile), script build-release.ps1, README e teste SingleAppStaticServingTests | validacao: dotnet test 49/49 ok, npm test 24/24 ok, typecheck ok, build ok | arquivos: frontend/vite.config.ts, src/X32Mixer.Server/Program.cs, scripts/build-release.ps1, README.md, tests/X32Mixer.Server.Tests/SingleAppStaticServingTests.cs
