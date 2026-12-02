# X32 Web Mixer

Interface web de mixagem em tempo real para consoles digitais **Behringer X32** e **Midas M32** via protocolo **OSC sobre UDP (porta `10023`)**, inspirada na experiência visual do Soundcraft Ui24R.

## Visão geral

O projeto combina um servidor local em **C# (.NET / ASP.NET Core)** — responsável por centralizar a comunicação UDP OSC com a mesa e multiplexar uma única sessão `/xremote` para múltiplos dispositivos na rede local (LAN) — com um frontend em **React + TypeScript + HTML5 Canvas** para controle fluido de faders e VU meters a 60 fps.

## Escopo do MVP

- **32 Channel Strips (`CH 1`–`CH 32`)** com rolagem horizontal e seleção rápida de bancos (`1–16`, `17–32`, `Todos`):
  - Display numérico em `dB` (`-∞` a `+10.0 dB`, curva X32 de 1024 passos)
  - Fader vertical de volume e slider horizontal de `PAN` (`100L`–`C`–`100R`) com reset rápido por duplo clique
  - Botões `MUTE` (lógica `/mix/on`) e `SOLO` (`/-stat/solosw/01..32`)
  - Medidor VU vertical em `<canvas>` (verde → amarelo → laranja, cinza atenuado quando mutado e indicador vermelho de *clip* travado limpável por clique)
  - Cor somente leitura da scribble strip da X32 e nome do canal editável inline (até 12 caracteres ASCII, fallback `CH 1`..`CH 32`)
- **Canal `MASTER` (Main Stereo L/R) fixo à direita** com display de `dB`, botão `MUTE`, VU meter estéreo L/R com *clip* travado e fader Master
- **Barra superior** com status de conexão, botão `CLEAR SOLO` (`/-action/clearsolo`) e modal de conexão por IP/porta com histórico salvo localmente
- **Modo Simulador X32 embutido** para desenvolvimento, testes e demonstração sem console físico

## Arquitetura planejada

- **Backend:** C# / ASP.NET Core (single-app servindo o build estático do frontend em `wwwroot/`), proxy UDP OSC (`Span<byte>`/`BinaryPrimitives`), SignalR (`/hubs/mixer`) e persistência local em `data/connections.json`.
- **Frontend:** React + TypeScript + Vite, renderização de VU meters via `<canvas>` + `requestAnimationFrame` lendo de `Float32Array` fora do estado React, e Pointer Events para mouse e telas touch.

## Documentação e backlog

- [PRD — Especificação do Produto](doc/prd.md)
- [Índice de Histórias e Ondas de Execução](doc/stories/INDEX.md)
- [Progresso do Desenvolvimento](doc/progress.md)

## Status do projeto

Especificação concluída e quebrada em **10 histórias** organizadas em **5 ondas** de execução (pronto para iniciar a Onda 1: `H-001`, `H-002` e `H-003`).
