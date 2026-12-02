---
prd: x32-web-mixer
titulo: X32 Web Mixer (MVP)
status: quebrado-em-historias
iteracao: 2
criado: 2026-12-01T22:36Z
atualizado: 2026-12-02T01:14Z
---

# PRD — X32 Web Mixer (MVP)

## 1. Contexto e problema
A mesa digital Behringer X32 (e família compatível Midas M32) expõe controle remoto via protocolo binário OSC sobre UDP na porta `10023`. Hoje, operar a mesa remotamente exige aplicativos nativos específicos por sistema operacional (X32-Edit, Mixing Station), o que dificulta acesso rápido via navegador em qualquer computador ou tablet na rede local (LAN). Além disso, navegadores web não suportam sockets UDP crus e o console X32 impõe um limite rígido de **4 clientes simultâneos** registrados em `/xremote`. O sistema resolve essas dores oferecendo uma interface web responsiva inspirada no Soundcraft Ui24R, sustentada por um backend local que centraliza a comunicação OSC e multiplexa o estado em tempo real para múltiplos navegadores.

## 2. Objetivo e resultado esperado
Entregar um MVP funcional de mixer web para controle remoto dos 32 canais de entrada e Master L/R da X32 em tempo real, com fluidez visual comparável a consoles web dedicados.

Sinais observáveis de sucesso:
- Comando de fader/mute/solo/pan enviado pelo navegador reflete na X32 em **≤ 50 ms** na rede local (LAN).
- Alterações feitas na superfície física da X32 aparecem nos navegadores conectados em **≤ 100 ms**.
- VU meters dos 32 canais + Master L/R operam com taxa de recebimento de **20 Hz** (50 ms) da X32 e renderização fluida a **60 fps** em `<canvas>` sem quedas de frame ao arrastar faders.
- Múltiplos navegadores conectados simultaneamente compartilham **1 única sessão** `/xremote` no console.

## 3. Escopo
### Dentro
- **Backend C# (.NET 8/9 ASP.NET Core):** ponte UDP OSC (porta `10023`) ↔ WebSocket/SignalR, gerenciamento de handshake (`/info`), sincronização inicial (`/node`), keep-alive (`/xremote` e `/renew`), decodificação de blobs `/meters`, multiplexação de estado para múltiplos clientes web e entrega do build estático do frontend (modelo **single-app** em produção; Vite com proxy em desenvolvimento).
- **Conexão e Modo Simulador:** modal/tela de conexão por IP (porta configurável, padrão `10023`), histórico de mesas salvas em arquivo JSON local e **Modo Simulador X32** embutido no backend para desenvolvimento e testes sem hardware físico.
- **Interface Web (React + TypeScript + Canvas):** layout inspirado no Soundcraft Ui24R contendo:
  - Barra superior com status de conexão, botão para trocar/conectar mesa ou ativar Simulador, seletor rápido de bancos (`1–16`, `17–32`, `Todos`) e botão `CLEAR SOLO` (`/-action/clearsolo`) iluminado quando houver algum solo ativo (`/-stat/solo`).
  - **32 Channel Strips** (`CH 1`–`CH 32`) com scroll horizontal; cada strip exibe: indicador numérico em `dB` (`-∞` a `+10.0 dB`), slider horizontal de `PAN` (`100L`–`C`–`100R`), botões `MUTE` e `SOLO`, medidor VU vertical em `<canvas>` com gradiente de cor por nível (atenuado em cinza quando mutado) e alerta vermelho de *clip* travado (*latched*) no topo limpável por clique, fader vertical (`-∞` a `+10 dB`) e rodapé com cor somente leitura da X32 e nome do canal editável (até 12 caracteres ASCII, fallback `CH 1`..`CH 32`).
  - **Canal Master L/R fixo** à direita com display de `dB`, botão `MUTE`, VU meter estéreo (L/R) com indicador vermelho de *clip* travado (limpável por clique) e fader vertical Master (destaque visual vermelho).
- Sincronização bidirecional em tempo real entre X32 física, backend e todos os clientes web conectados.

### Fora (explícito)
- Processamento DSP de canal: Gate, Compressor/Dynamics, EQ paramétrico (4/6 bandas), HPF, Delay, Insert, Preamp Gain analógico (`/headamp`), +48V Phantom Power e Inversão de Fase.
- Ações extras de console no Master/Monitor: `MUTE ALL`, `DIM` (`/config/solo/dim`) e edição da cor do canal (`/config/color` é somente leitura).
- Tratamento visual/UI especial para pares estéreo linkados (`/config/chlink` segue apenas o sincronismo nativo da X32).
- Outros barramentos no MVP: Aux In (`1–8`), FX Returns (`1–8`), Mix Buses (`1–16`), Sends on Faders, Matrix (`1–6`), Main Mono/Center (`/main/m`) e Grupos DCA (`1–8`).
- Analisador de espectro RTA (`/meters/15`), rack de efeitos (`FX1..8`), roteamento de I/O (`/config/routing`), gerenciamento de Shows/Cenas/Snippets (`/-show`) e gravador USB (`/-usb`/`/-stat/tape`).
- Autenticação de usuários, perfis/permissões (RBAC) e exposição pública na internet (uso estritamente em LAN).
- Descoberta automática por broadcast/mDNS e transporte via MIDI SysEx.

## 4. Usuários e atores
- **Operador de Áudio (Técnico de Som):** único papel humano no MVP; acessa livremente pela LAN sem login e tem permissão total para conectar/desconectar console, ativar simulador e controlar fader, PAN, Mute e Solo dos 32 canais e Master L/R.
- **Console Behringer X32 / Midas M32 (Sistema Externo):** servidor OSC sobre UDP na porta `10023`, fonte de verdade do estado de mixagem e emissor dos fluxos `/xremote` e `/meters`.

## 5. Requisitos funcionais
| ID | Requisito | Prioridade | Origem |
|----|-----------|------------|--------|
| RF-01 | O sistema deve conectar-se a uma mesa X32/M32 informando IP e porta UDP (padrão `10023`), validando a conexão via `/info` e exibindo modelo, firmware e status (Conectado / Conectando / Desconectado / Simulador). | must | usuário |
| RF-02 | O sistema deve salvar e listar conexões recentes (nome/rótulo, IP, porta, último uso) em arquivo local no backend para reconexão rápida. | must | usuário |
| RF-03 | O sistema deve oferecer um Modo Simulador X32 embutido que emule os 32 canais, Master L/R, comandos bidirecionais entre clientes e sinais de VU meter (incluindo picos de *clip*) sem console físico. | must | usuário |
| RF-04 | O sistema deve exibir 32 Channel Strips (`CH 1`–`CH 32`) com rolagem horizontal e abas de banco rápido (`1–16`, `17–32`, `Todos`), mantendo o strip `MASTER` sempre fixo à direita. | must | usuário |
| RF-05 | Cada Channel Strip deve exibir o nome personalizado do canal (`/ch/XX/config/name`) com fallback `CH 1`..`CH 32` quando vazio, e permitir ao operador renomear o canal pela interface web (até 12 caracteres ASCII). | must | usuário |
| RF-06 | Cada Channel Strip deve possuir fader vertical de volume com faixa de `-∞` até `+10.0 dB` (`/ch/XX/mix/fader`) e indicador numérico do valor em `dB`. | must | usuário |
| RF-07 | Cada Channel Strip deve possuir fader horizontal de `PAN` (`100L` a `100R`, centro `0`) mapeado para `/ch/XX/mix/pan`. | must | usuário |
| RF-08 | Cada Channel Strip deve possuir botões de `MUTE` (`/ch/XX/mix/on`) e `SOLO` (`/-stat/solosw/01..32`) com estado visual ativo/inativo sincronizado. | must | usuário |
| RF-09 | Cada Channel Strip deve exibir um medidor VU vertical em tempo real (`/meters/1`) com gradiente de cor por proximidade do topo, visual atenuado/cinza quando mutado e indicador vermelho de *clip* travado (*latched*) no topo que limpa ao ser clicado. | must | usuário |
| RF-10 | O canal `MASTER` fixo à direita deve controlar o fader (`/main/st/mix/fader`), exibir o valor numérico em `dB`, medidor VU estéreo L/R (`/meters/2`) com indicador vermelho de *clip* travado (limpável ao clicar) e controle de `MUTE` (`/main/st/mix/on`). | must | usuário |
| RF-11 | O sistema deve sincronizar em tempo real, de forma bidirecional, alterações feitas na superfície física da X32 e entre todos os navegadores conectados ao backend. | must | inferido |
| RF-12 | O sistema deve permitir reset rápido para valores nominais (duplo clique no fader para `0.0 dB` e duplo clique no PAN para centro `0`). | should | inferido |
| RF-13 | O sistema deve exibir a cor configurada no scribble strip da X32 (`/ch/XX/config/color`) em modo somente leitura como destaque visual no rodapé do Channel Strip. | must | usuário |
| RF-14 | A barra superior deve exibir o botão `CLEAR SOLO`, destacado quando houver ao menos um solo ativo (`/-stat/solo`), que ao ser clicado limpa todos os solos ativos via `/-action/clearsolo`. | must | usuário |

## 6. Regras de negócio
- **RN-01 (Curva de Fader X32):** Conversão entre float OSC `[0.0, 1.0]` e `dB` usa a curva linear por partes de 4 segmentos (quantização de 1024 passos, divisor `1023`): `f = 0.0` → `-∞`; `[0.0..0.0625]` → `-90..-60 dB` (`f*480 - 90`); `[0.0625..0.25]` → `-60..-30 dB` (`f*160 - 70`); `[0.25..0.50]` → `-30..-10 dB` (`f*80 - 50`); `[0.50..1.0]` → `-10..+10 dB` (`f*40 - 30`), sendo `0.75 = 0.0 dB`.
- **RN-02 (Lógica Invertida de Mute):** No X32, `/ch/XX/mix/on` e `/main/st/mix/on` representam canal **ligado**: valor `0` (`OFF`) = **Mutado** (botão MUTE aceso na UI); valor `1` (`ON`) = **Ativo/Desmutado**.
- **RN-03 (Formatação de Endereços OSC):** Índices de canal e solo usam 2 dígitos com zero à esquerda (`01..32`); ex.: `/ch/01/mix/fader`, `/-stat/solosw/01`.
- **RN-04 (Nome, Edição e Fallback):** Nomes enviados para `/ch/XX/config/name` aceitam de `0` a `12` caracteres ASCII imprimíveis (`0x20..0x7E`); caracteres fora dessa faixa são removidos/rejeitados e excesso é truncado em 12 caracteres. Se o nome for nulo, vazio ou composto apenas por espaços, exibir `CH <N>` sem zero à esquerda (`CH 1`..`CH 32`); no Master, fallback `MASTER`.
- **RN-05 (Escala de PAN):** `/ch/XX/mix/pan` é `linf [-100.0, 100.0, 2.0]` mapeado para `[0.0, 1.0]` (`0.5` = centro `C`, `< 0.5` = esquerda `L`, `> 0.5` = direita `R`).
- **RN-06 (Faixas Visuais do VU Meter, Mute e Clip Travado):** Valores float lineares recebidos em `/meters/1` (índices `0..31` = canais 1..32) e `/meters/2` (índices `22..23` = Main L/R) são convertidos via `dBFS = 20 * log10(val)` (`val <= 0` → `-∞`). Quando o canal está ativo (`muted == false`), as faixas de cor são: verde (`-60` a `-18 dBFS`), amarelo (`-18` a `-6 dBFS`) e laranja (`-6` a `-1 dBFS`); quando `muted == true`, a barra é renderizada em escala de cinza atenuada. Ao atingir `val >= 0.99` (`≥ -0.1 dBFS`), o indicador vermelho de *clip* no topo acende e permanece travado (*latched*) até o operador clicar no indicador daquele strip para limpar.
- **RN-07 (Keep-Alive e Timeout OSC):** O backend deve reenviar `/xremote` e `/renew` (ou renovar `/meters/1` e `/meters/2`) a cada **8 segundos** (timeout do X32 é 10 segundos). Ausência de resposta `/info` ou pacotes de meter por **12 segundos** marca a sessão como desconectada.
- **RN-08 (Controle de Fluxo e Zero Jitter):** Na carga inicial, enviar requisições `/node` com intervalo de **3 ms** entre pacotes para evitar saturação de buffer UDP em Wi-Fi. Durante arrasto contínuo de fader/PAN, o frontend aplica atualização otimista local e limita o envio ao backend a no máximo **1 mensagem a cada 25 ms (40 Hz)** por parâmetro, ignorando ecos atrasados do mesmo parâmetro enquanto o ponteiro estiver ativo.
- **RN-09 (Transporte UDP e Endianness Híbrida):** O backend deve reutilizar a mesma instância de socket UDP (mesma porta local) para envio e recepção. Pacotes OSC padrão usam Big-Endian alinhado em 4 bytes; payloads internos de blobs `,b` (`/meters`) têm `int1` (tamanho) em Big-Endian e `int2` (contagem) + `float32[]` em Little-Endian.
- **RN-10 (Multiplexação de Sessão):** O backend mantém no máximo **1 sessão OSC ativa** por vez (real ou simulador) e distribui snapshot inicial, deltas de parâmetros e frames de meters para todos os clientes WebSocket conectados.
- **RN-11 (Clear Solo):** O estado global `anySoloActive` é verdadeiro quando `/-stat/solo` for `1` ou qualquer canal `01..32` possuir `solo == true`. Acionar `CLEAR SOLO` envia `/-action/clearsolo` com `int 1` (e no Modo Simulador zera `solo` de todos os 32 canais e publica o delta).

## 7. Requisitos não funcionais
- **RNF-01 (Performance UI):** Renderização dos 32 VU meters + 2 meters Master L/R em `<canvas>` dirigida por `requestAnimationFrame` lendo de `Float32Array` fora do estado React, mantendo **≥ 55 fps** em desktop e tablets modernos com uso de CPU do navegador **< 25%**.
- **RNF-02 (Latência e Throughput):** Processamento de pacote OSC → broadcast WebSocket no backend em **< 5 ms** (p95), utilizando parsing com `Span<byte>`/`BinaryPrimitives` sem alocações por frame de meter.
- **RNF-03 (Concorrência):** Suportar até **10 clientes web simultâneos** conectados ao mesmo backend sem degradação da taxa de 20 Hz dos meters e consumindo apenas 1 dos 4 slots `/xremote` da X32.
- **RNF-04 (Segurança e Rede):** Sem autenticação no MVP; aplicação destinada exclusivamente a redes locais (LAN) confiáveis, com endereço de bind HTTP configurável (padrão `0.0.0.0:5000` ou porta definida em `appsettings.json`).
- **RNF-05 (Compatibilidade e Toque):** Compatível com versões atuais de Chrome, Edge e Safari (desktop e iPad/Android tablets), usando Pointer Events para suportar mouse e arrasto por toque (incluindo ajuste simultâneo de múltiplos faders em telas touch).
- **RNF-06 (Observabilidade):** Logs estruturados no backend registrando conexão/desconexão com console, timeouts de handshake, erros de parsing OSC e contagem de clientes web ativos.
- **RNF-07 (Resiliência):** Se a rede com a X32 cair durante o uso, o sistema exibe alerta não-destrutivo e permite reconexão automática/manual sem perder o histórico salvo nem travar a interface.
- **RNF-08 (Empacotamento Single-App):** Em desenvolvimento, o frontend Vite roda com proxy HTTP/WebSocket apontando para o backend ASP.NET Core; em produção, o build estático do React é servido diretamente de `wwwroot/` pelo próprio servidor ASP.NET Core em uma única porta HTTP.

## 8. Modelo de dados
### Estado em Memória (Backend → Snapshot/Deltas WebSocket)
- **`ConsoleSession`**: `mode` (`Disconnected | Real | Simulator`), `status` (`Idle | Connecting | Connected | Reconnecting | Error`), `ipAddress` (`string?`), `port` (`int`), `consoleModel` (`string?`), `firmwareVersion` (`string?`), `anySoloActive` (`bool`), `lastActivityUtc` (`DateTimeOffset`), `errorMessage` (`string?`).
- **`ChannelStripState`** (`32` instâncias, `index: 1..32`): `index` (`int`), `name` (`string`, máx 12 chars ASCII), `color` (`int 0..15`, somente leitura), `fader` (`float 0..1`), `faderDb` (`float`), `pan` (`float 0..1`), `muted` (`bool`), `solo` (`bool`).
- **`MasterStripState`** (`1` instância): `name` (`string`), `fader` (`float 0..1`), `faderDb` (`float`), `pan` (`float 0..1`), `muted` (`bool`).
- **`MeterFrame`** (emitido a ~20 Hz): `timestampMs` (`long`), `channels` (`float[32]`), `mainLeft` (`float`), `mainRight` (`float`). *(Estado visual `clipped` por canal + Master L/R é mantido no cliente no buffer de renderização do Canvas até clique de limpeza.)*

### Persistência Local (`data/connections.json` no Backend)
- **`SavedConsoleConnection`**: `id` (`Guid`), `label` (`string`, máx 40 chars), `ipAddress` (`string`, único com `port`), `port` (`int`, padrão `10023`), `consoleModel` (`string?`), `firmwareVersion` (`string?`), `lastConnectedAt` (`DateTimeOffset`).

## 9. Fluxos principais
1. **Conectar a uma X32 real:**
   - Operador abre o app → visualiza modal/barra de conexão com histórico salvo e opção "Modo Simulador".
   - Informa IP (ou seleciona salvo) e clica em **Conectar**.
   - Backend envia `/info` via UDP (timeout 500 ms) → recebe modelo/firmware → persiste/atualiza entrada em `connections.json`.
   - Backend consulta estado inicial dos 32 canais (`/node ch/01/config`, `ch/01/mix`, `/-stat/solosw/01..32`) e Master (`/node main/st/config`, `main/st/mix`) com espaçamento de 3 ms → registra `/xremote` e `/meters/1` + `/meters/2` → inicia timer de 8 s → envia `StateSnapshot` aos navegadores.
   - *Desvio (IP inacessível):* após timeout de 500 ms (com 2 tentativas), backend retorna erro amigável ("Console não respondeu em `<ip>:10023`") e mantém interface pronta para nova tentativa ou Modo Simulador.
   - *Desvio (queda durante o show):* sem heartbeat/meters por 12 s, backend muda status para `Reconnecting`, notifica clientes com banner de aviso e tenta novo `/info` a cada 3 s.
2. **Ativar Modo Simulador:**
   - Operador seleciona **Modo Simulador** → backend encerra eventual socket UDP, carrega estado simulado (32 canais com nomes variados + canais sem nome para validar fallback `CH N` + Master), inicia gerador de `MeterFrame` a 20 Hz com picos periódicos de *clip* e publica `StateSnapshot` para todos os clientes.
3. **Ajustar Fader, PAN, Mute, Solo, Clear Solo ou Renomear Canal:**
   - Operador interage com controle no strip (ou clica em `CLEAR SOLO` na barra superior) → UI aplica atualização otimista imediata e envia comando via WebSocket/SignalR (com throttle de 25 ms em drags).
   - Para renomear canal, operador clica/edita o nome no rodapé do strip → UI valida até 12 caracteres ASCII imprimíveis → confirma (Enter/blur) enviando comando `SetChannelName` → backend envia `/ch/XX/config/name ,s <nome>` e faz broadcast; cancelar (Esc) reverte ao nome anterior.
   - Backend valida faixa, atualiza estado em memória, envia comando OSC SET correspondente (ou aplica no Simulador) e faz broadcast do delta para os demais navegadores conectados.
   - *Desvio (alteração na mesa física):* X32 envia pacote via `/xremote` → backend atualiza memória e publica delta para todos os navegadores (ignorado localmente apenas no controle em arrasto ativo).
4. **Atualização Contínua de VU Meters e Limpeza de Clip:**
   - X32 (ou Simulador) entrega blobs `/meters/1` e `/meters/2` a cada ~50 ms → backend decodifica floats Little-Endian e transmite `MeterFrame` compacto via WebSocket → frontend grava em `Float32Array` compartilhado (fora do React state) → `requestAnimationFrame` desenha barras com gradiente verde/amarelo/laranja (ou escala de cinza se `muted == true`) e trava o indicador vermelho de *clip* ao atingir `≥ -0.1 dBFS` até clique do operador sobre o indicador.

## 10. Decisões técnicas
| # | Decisão | Alternativas descartadas | Motivo | Iteração |
|---|---------|--------------------------|--------|----------|
| 1 | Backend em **C# (.NET 8/9 ASP.NET Core)** com proxy UDP OSC + WebSockets/SignalR | Java (Spring Boot + Netty/WebSocket) | Experiência do usuário + parsing binário zero-alloc (`Span<byte>`/`BinaryPrimitives`), menor uso de RAM e deploy simples em máquina local | 1 |
| 2 | Frontend em **React + TypeScript** com VU meters renderizados em **HTML5 `<canvas>` + `requestAnimationFrame`** fora do estado React | Vue 3; renderização de meters via DOM/React state | Isolar o loop de 60 fps em Canvas elimina o gargalo de reatividade (empatando React e Vue); React traz ecossistema mais amplo | 1 |
| 3 | Tela principal com **32 canais (`CH 1–32`)**, scroll horizontal + abas rápidas (`1–16`, `17–32`, `Todos`) + **Master L/R fixo à direita** | 16 canais apenas; incluir Aux/Bus/DCA no MVP | Cobre integralmente as entradas da X32 mantendo escopo enxuto e focado no MVP | 1 |
| 4 | Uso em **LAN sem autenticação**, com backend multiplexando **1 sessão `/xremote`** para múltiplos navegadores | Login/RBAC no MVP; cliente único; UDP direto do browser | Browsers não abrem UDP e a X32 limita `/xremote` a 4 clientes; multiplexação no backend resolve uso multi-tablet na LAN | 1 |
| 5 | Conexão por **IP via UI** com histórico salvo em JSON local + **Modo Simulador X32 embutido** | IP fixo em env var; depender só de mesa real ou X32-Edit | Permite desenvolver, testar e demonstrar todo o fluxo (incluindo meters e clip) sem hardware físico conectado | 1 |
| 6 | Barra superior com **`CLEAR SOLO`** (`/-action/clearsolo`), Master com **`MUTE`**, e indicador de *clip* **travado (*latched*) limpável por clique** | `MUTE ALL` e `DIM` no MVP; auto-reset temporizado de clip | Mantém controle seguro ao vivo (evita perder registro visual de clip e permite limpar todos os solos com 1 toque) sem inflar o MVP | 2 |
| 7 | **Renomeação de canais** pela UI (até 12 chars ASCII em `/ch/XX/config/name`) com **cor somente leitura** (`/config/color`) | Nomes somente leitura; edição de cores no MVP | Atende à rotina de passagem de som sem adicionar picker de cores da X32 no MVP | 2 |
| 8 | Empacotamento **Single-App ASP.NET Core** (Vite + .NET com proxy em dev; `wwwroot/` servido em porta única em produção) | Docker Compose com 2 containers; processos independentes sem empacotamento | Reduz fricção para rodar localmente na máquina da igreja/evento com um único executável e uma porta | 2 |
| 9 | VU meter renderizado em **cinza atenuado quando mutado**; pares estéreo linkados (`/config/chlink`) sem UI especial no MVP | Meter colorido mesmo mutado; badges/controle de link estéreo | Reproduz o feedback claro do Soundcraft Ui24R de que o canal tem sinal mas está fechado na mix, mantendo escopo enxuto | 2 |

## 11. Critérios de aceite (nível produto)
1. **Conexão e histórico:** Informando IP válido de uma X32 (ou emulador OSC na porta `10023`), o status muda para Conectado exibindo modelo/firmware em até 2 s e o console passa a constar na lista de conexões recentes após recarregar a página.
2. **Modo Simulador:** Ao ativar o Modo Simulador sem nenhuma mesa na rede, os 32 canais e o Master carregam em até 1 s com VU meters oscilando continuamente e comandos sincronizando entre duas abas abertas do navegador.
3. **Nome, edição e cor:** Um canal cujo `/ch/XX/config/name` é `""` exibe `CH <N>` (ex.: `CH 3`) e a cor do scribble strip da X32 em modo somente leitura; ao renomear o canal na UI para `"Voz Lead"` e confirmar, `/ch/XX/config/name` recebe `"Voz Lead"` (truncado em 12 chars ASCII) e o novo nome aparece em outros navegadores conectados; limpar para vazio restaura `CH <N>`.
4. **Fader e dB:** Arrastar o fader de um canal do mínimo ao máximo atualiza o display de `-∞` até `+10.0 dB` (`0.0 dB` em 75% do curso) e envia o float OSC correspondente em `/ch/XX/mix/fader` dentro da precisão de 1024 passos.
5. **PAN:** Mover o slider horizontal de PAN atualiza `/ch/XX/mix/pan` entre `0.0` (`100L`), `0.5` (`C`) e `1.0` (`100R`).
6. **Mute, Solo e Clear Solo:** Clicar em `MUTE` envia `0` em `/ch/XX/mix/on` e acende o botão em estado mutado; desmutar envia `1`. Clicar em `SOLO` alterna `/-stat/solosw/XX` entre `1` e `0` e acende o indicador `CLEAR SOLO` na barra superior; clicar em `CLEAR SOLO` envia `/-action/clearsolo` (`1`) e desativa todos os solos.
7. **VU Meter, Mute visual e Clip travado:** Sinais variando entre `-60 dBFS` e `0 dBFS` animam suavemente o medidor vertical mudando de verde → amarelo → laranja; ao mutar o canal, o medidor continua respondendo em escala de cinza atenuada; sinais `≥ -0.1 dBFS` acendem e mantêm travado o indicador vermelho de *clip* no topo até o operador clicar sobre ele para limpar.
8. **Navegação, Master fixo e Single-App:** Alternar entre `1–16`, `17–32` e `Todos` ou rolar horizontalmente mantém o canal `MASTER` fixo na lateral direita controlando `/main/st/mix/fader`, `/main/st/mix/on` e exibindo VU estéreo L/R; o build de produção é servido em uma única porta HTTP pelo backend ASP.NET Core.
9. **Sincronia bidirecional e queda:** Alterar um fader na mesa física reflete na UI em < 100 ms; desconectar o cabo de rede exibe alerta de desconexão em até 12 s sem travar a página.

## 12. Riscos e premissas
| Tipo | Item | Impacto | Mitigação / como confirmar |
|------|------|---------|----------------------------|
| Risco | Saturação de buffer UDP em redes Wi-Fi 2.4 GHz na carga inicial | Perda de pacotes `/node`, deixando canais sem nome ou estado desatualizado | Espaçar requisições `/node` (3 ms) e validar resposta/retry na carga inicial |
| Risco | Limite de 4 clientes `/xremote` da X32 ocupado por outros apps (X32-Edit/iPads externos) | Backend não recebe atualizações assíncronas da mesa física | Documentar limite, centralizar clientes web no backend e detectar ausência de heartbeat |
| Risco | Jitter visual ao arrastar fader se eco `/xremote` chegar defasado | Fader "pula" sob o dedo/mouse do operador | Trava de eco local por parâmetro durante drag ativo + coalescência de 25 ms |
| Premissa | `/meters/1` (32 canais pre-fader) e `/meters/2` (Main L/R) entregam os níveis esperados pelo operador | Sinal pre-fader continua aparecendo com canal mutado | Atenuação visual em cinza no VU meter quando mutado deixa inequívoco que há sinal mas o canal está fechado |
| Premissa | `data/connections.json` no disco local do backend é suficiente para persistência do MVP | Sem necessidade de banco relacional nesta fase | Revisar apenas se futuramente entrarem usuários/cenas próprias |

## 13. Perguntas e respostas
| # | Pergunta | Por que importa | Bloqueia | Status | Resposta / absorvida em | Iteração |
|---|----------|-----------------|----------|--------|-------------------------|----------|
| P-01 | Qual combinação de stack Backend + Frontend adotar (C#/Java + React/Vue)? | Define arquitetura, toolchain e estratégia de performance dos meters | sim | respondida | C# (.NET 8/9 ASP.NET Core + WebSockets/SignalR) + React (TypeScript + Canvas para VU meters) → §3, §7, §10 #1, §10 #2 | 1 |
| P-02 | Quais canais e forma de navegação compõem a tela principal no MVP? | Delimita escopo do MVP e layout da tela principal | sim | respondida | 32 canais de entrada (CH 1–32) com scroll horizontal + abas de banco rápido (1–16 / 17–32 / Todos) + Master L/R fixo à direita → §3, §5 RF-04, §10 #3 | 1 |
| P-03 | Como será o modelo de acesso, autenticação e múltiplos operadores simultâneos? | Define RNF de segurança, atores e arquitetura de proxy `/xremote` | sim | respondida | LAN sem login, múltiplos navegadores/tablets simultâneos via backend compartilhando 1 sessão `/xremote` → §3, §4, §6 RN-10, §7 RNF-03/04, §10 #4 | 1 |
| P-04 | Como funcionará a conexão com a mesa, persistência e testes sem hardware? | Define modelo de dados, fluxos de conexão e viabilidade de validação sem X32 física | sim | respondida | Modal de conexão por IP (porta 10023) salvando histórico em arquivo local + Modo Simulador X32 embutido → §3, §5 RF-01..03, §8, §9, §10 #5 | 1 |
| P-05 | No canal Master e barra superior, incluir ações extras da referência (`MUTE ALL`, `DIM`, `CLEAR SOLO`) além do `MUTE` do Master? E o indicador vermelho de *clip* deve apagar automaticamente após X segundos ou ficar travado até o operador clicar? | Define requisitos funcionais finais do Master, comportamento de Solo/Clip e critérios de aceite | sim | respondida | `MUTE` no Master + `CLEAR SOLO` (`/-action/clearsolo`) na barra superior, sem `MUTE ALL`/`DIM`; *clip* vermelho travado (*latched*) até clicar para limpar → §3, §5 RF-09/10/14, §6 RN-06/11, §10 #6, §11 | 2 |
| P-06 | Os nomes e cores dos canais vindos da X32 (`/config/name`, `/config/color`) serão somente leitura no MVP ou o operador também pode renomear canais pela interface web? | Define se entra fluxo de edição/validação de 12 chars ASCII e comandos OSC de escrita em `config/name` | sim | respondida | Permitir renomear canal pela web (até 12 chars ASCII em `/ch/XX/config/name`) mantendo `/config/color` somente leitura → §3, §5 RF-05/13, §6 RN-04, §9 #3, §10 #7, §11 | 2 |
| P-07 | Como prefere empacotar/rodar o sistema: frontend React servido embutido pelo próprio backend ASP.NET Core (single-app) ou projetos/containers separados (ex.: Docker Compose)? | Define arquitetura de deploy, CORS e scripts de validação/build nas histórias | não | respondida | Single-app ASP.NET Core (Vite + .NET com proxy em dev; produção servindo build estático em `wwwroot/` na mesma porta) → §3, §7 RNF-08, §10 #8, §11 | 2 |
| P-08 | Quando um canal estiver mutado, o VU meter deve mudar de cor/atenuação visual (como no Soundcraft Ui24R)? E canais linkados em par estéreo (`/config/chlink`) precisam de tratamento especial no MVP? | Afeta regras de renderização do Canvas e sincronização de pares estéreo na X32 | não | respondida | Canal mutado exibe VU meter em cinza atenuado (estilo Soundcraft Ui24R); pares linkados (`/config/chlink`) seguem apenas sync nativo da X32 sem UI especial no MVP → §3, §5 RF-09, §6 RN-06, §10 #9, §12 | 2 |

## 14. Log de iterações
| Iteração | Data | O que entrou | Perguntas fechadas |
|----------|------|--------------|--------------------|
| 1 | 2026-12-01T22:36Z | Criação do PRD rascunho do X32 Web Mixer (MVP) com stack C# + React/Canvas, 32 canais + Master L/R fixo, proxy LAN multi-cliente `/xremote`, histórico JSON local e Modo Simulador X32 | P-01, P-02, P-03, P-04 |
| 2 | 2026-12-02T01:04Z | Fechamento de `CLEAR SOLO` + clip travado, edição de nome de canal (12 chars ASCII) com cor somente leitura, empacotamento Single-App ASP.NET Core e VU meter cinza quando mutado; status promovido a `pronto` | P-05, P-06, P-07, P-08 |
