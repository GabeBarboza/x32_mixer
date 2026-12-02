# X32 Web Mixer

Interface web de mixagem em tempo real para consoles digitais **Behringer X32** e **Midas M32** via protocolo **OSC sobre UDP (porta `10023`)**, inspirada na experiência visual do Soundcraft Ui24R.

## Visão geral

O projeto combina um servidor local em **C# (.NET / ASP.NET Core)** — responsável por centralizar a comunicação UDP OSC com a mesa e multiplexar uma única sessão `/xremote` para múltiplos dispositivos na rede local (LAN) — com um frontend em **React + TypeScript + HTML5 Canvas** para controle fluido de faders e VU meters a 60 fps.

## Requisitos

- **.NET SDK 10.0** (para compilar e executar o servidor `X32Mixer.Server`)
- **Node.js 24+** e **npm** (para compilar o frontend React/Vite)

## Como rodar em desenvolvimento (Backend + Vite)

Em desenvolvimento, o backend ASP.NET Core roda na porta `5000` e o Vite dev server na porta `5173` (com proxy automático de `/api` e `/hubs` para `localhost:5000`):

1. **Terminal 1 — Backend:**
   ```powershell
   dotnet run --project src/X32Mixer.Server
   ```
2. **Terminal 2 — Frontend:**
   ```powershell
   npm --prefix frontend install
   npm --prefix frontend run dev
   ```
3. Acesse `http://localhost:5173` no navegador.

## Como gerar e rodar o build Single-App (Produção / LAN)

Em produção, o X32 Web Mixer roda como um **Single-App ASP.NET Core**: o build do frontend é gerado diretamente em `src/X32Mixer.Server/wwwroot/` e servido na mesma porta HTTP (`5000`) sem precisar de Node/Vite em execução.

1. Execute o script de build a partir da raiz do repositório:
   ```powershell
   .\scripts\build-release.ps1
   ```
2. Inicie apenas o servidor .NET:
   ```powershell
   dotnet run --project src/X32Mixer.Server -c Release
   ```
3. Acesse `http://localhost:5000` na máquina local ou `http://<ip-da-maquina>:5000` em qualquer computador/tablet da mesma rede local (LAN).

> **Aviso sobre o limite `/xremote` da X32/M32:** O console X32/M32 aceita no máximo **4 clientes `/xremote` simultâneos** via UDP. O `X32Mixer.Server` atua como proxy centralizado (1 única sessão `/xremote` com a mesa) e distribui o estado em tempo real via SignalR para quantos navegadores/tablets forem necessários na LAN. Evite abrir outros aplicativos concorrentes (ex.: X32-Edit, Mixing Station) em excesso para não esgotar as 4 vagas do console.

## Testes

```powershell
# Frontend (typecheck + Vitest)
npm --prefix frontend run typecheck
npm --prefix frontend test

# Backend (.NET)
dotnet test X32Mixer.sln
```

## Escopo do MVP

- **32 Channel Strips (`CH 1`–`CH 32`)** com rolagem horizontal e seleção rápida de bancos (`1–16`, `17–32`, `Todos`):
  - Display numérico em `dB` (`-∞` a `+10.0 dB`, curva X32 de 1024 passos)
  - Fader vertical de volume e slider horizontal de `PAN` (`100L`–`C`–`100R`) com reset rápido por duplo clique
  - Botões `MUTE` (lógica `/mix/on`) e `SOLO` (`/-stat/solosw/01..32`)
  - Medidor VU vertical em `<canvas>` (verde → amarelo → laranja, cinza atenuado quando mutado e indicador vermelho de *clip* travado limpável por clique)
  - Cor somente leitura da scribble strip da X32 e nome do canal editável inline (até 12 caracteres ASCII, fallback `CH 1`..`CH 32`)
- **Canal `MASTER` (Main Stereo L/R) fixo à direita** com display de `dB`, botão `MUTE`, VU meter estéreo L/R com *clip* travado e fader Master
- **Barra superior** com status de conexão, botão `CLEAR SOLO` (`/-action/clearsolo`) e modal de conexão por IP/porta com histórico salvo localmente (`data/connections.json`)
- **Modo Simulador X32 embutido** para desenvolvimento, testes e demonstração sem console físico

## Documentação e backlog

- [PRD — Especificação do Produto](doc/prd.md)
- [Índice de Histórias e Ondas de Execução](doc/stories/INDEX.md)
- [Progresso do Desenvolvimento](doc/progress.md)
