# Índice de histórias — X32 Web Mixer (MVP)

Gerado de `doc/prd.md` (iteração 2) em 2026-12-02T01:06Z.
Status de execução: `doc/progress.md`. Este arquivo é o dono do campo `onda`.

## Ondas
Histórias da mesma onda não dependem entre si e podem rodar em paralelo, em sessões diferentes.

- **Onda 1** (sem dependências): H-001, H-002, H-003
- **Onda 2**: H-004 (← H-001, H-002), H-005 (← H-001)
- **Onda 3**: H-006 (← H-003, H-004), H-007 (← H-004, H-005)
- **Onda 4**: H-008 (← H-006), H-009 (← H-006)
- **Onda 5**: H-010 (← H-007, H-008, H-009)

## Histórias
| ID | Título | Onda | Depende de | Bloqueia | Tamanho | RF |
|----|--------|------|------------|----------|---------|-----|
| H-001 | Criar núcleo binário OSC X32/M32 e conversões de domínio | 1 | — | H-004, H-005 | M | RF-05, RF-06, RF-07, RF-08, RF-09, RF-10, RF-13, RF-14 |
| H-002 | Implementar armazenamento local de conexões recentes em JSON | 1 | — | H-004 | P | RF-02 |
| H-003 | Estruturar frontend React/Vite, motor VU Canvas 60 fps e controles de fader/PAN | 1 | — | H-006 | M | RF-06, RF-07, RF-09, RF-10, RF-12, RF-13 |
| H-004 | Implementar servidor ASP.NET Core, Modo Simulador X32, Hub SignalR e API de conexões | 2 | H-001, H-002 | H-006, H-007 | M | RF-01, RF-02, RF-03, RF-05, RF-06, RF-07, RF-08, RF-10, RF-11, RF-13, RF-14 |
| H-005 | Implementar driver UDP OSC real para X32/M32 com /info, carga /node, /xremote e reconexão | 2 | H-001 | H-007 | M | RF-01, RF-05, RF-06, RF-07, RF-08, RF-09, RF-10, RF-11, RF-13, RF-14 |
| H-006 | Integrar SignalR no frontend e entregar mesa de 32 canais + Master L/R fixo | 3 | H-003, H-004 | H-008, H-009 | M | RF-03, RF-04, RF-05, RF-06, RF-07, RF-08, RF-09, RF-10, RF-11, RF-12, RF-13 |
| H-007 | Integrar driver UDP X32 real no servidor com persistência automática e recuperação de queda | 3 | H-004, H-005 | H-010 | P | RF-01, RF-02, RF-05, RF-06, RF-07, RF-08, RF-09, RF-10, RF-11, RF-13, RF-14 |
| H-008 | Implementar barra superior (CLEAR SOLO, status, alerta de queda) e modal de conexão | 4 | H-006 | H-010 | M | RF-01, RF-02, RF-03, RF-04, RF-14 |
| H-009 | Implementar edição inline de nome de canal (ASCII 12 chars) com fallback e sincronia | 4 | H-006 | H-010 | P | RF-05, RF-11 |
| H-010 | Finalizar empacotamento Single-App ASP.NET Core e validação E2E multi-cliente | 5 | H-007, H-008, H-009 | — | P | RF-03, RF-04, RF-11 |

## Grafo
```mermaid
graph LR
  H-001["H-001 Nucleo OSC e Dominio"] --> H-004["H-004 Server Simulador SignalR"]
  H-002["H-002 Storage JSON Conexoes"] --> H-004
  H-001 --> H-005["H-005 Driver UDP X32 Real"]
  H-003["H-003 Frontend Canvas e Controles"] --> H-006["H-006 Mesa 32ch e Master SignalR"]
  H-004 --> H-006
  H-004 --> H-007["H-007 Integrar Driver Real no Server"]
  H-005 --> H-007
  H-006 --> H-008["H-008 TopBar ClearSolo e Modal Conexao"]
  H-006 --> H-009["H-009 Edicao Inline Nome Canal"]
  H-007 --> H-010["H-010 Single-App e Validacao E2E"]
  H-008 --> H-010
  H-009 --> H-010
```

## Cobertura do PRD
| RF | Histórias | Coberto |
|----|-----------|---------|
| RF-01 | H-004, H-005, H-007, H-008 | sim |
| RF-02 | H-002, H-004, H-007, H-008 | sim |
| RF-03 | H-004, H-006, H-008, H-010 | sim |
| RF-04 | H-006, H-008, H-010 | sim |
| RF-05 | H-001, H-004, H-005, H-006, H-007, H-009 | sim |
| RF-06 | H-001, H-003, H-004, H-005, H-006, H-007 | sim |
| RF-07 | H-001, H-003, H-004, H-005, H-006, H-007 | sim |
| RF-08 | H-001, H-004, H-005, H-006, H-007 | sim |
| RF-09 | H-001, H-003, H-005, H-006, H-007 | sim |
| RF-10 | H-001, H-003, H-004, H-005, H-006, H-007 | sim |
| RF-11 | H-004, H-005, H-006, H-007, H-009, H-010 | sim |
| RF-12 | H-003, H-006 | sim |
| RF-13 | H-001, H-003, H-004, H-005, H-006, H-007 | sim |
| RF-14 | H-001, H-004, H-005, H-007, H-008 | sim |
