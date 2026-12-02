import { useEffect } from 'react';
import { MixerBoard } from './components/mixer/MixerBoard';
import { mixerClient } from './realtime/mixerClient';
import { useMixerStore } from './store/mixerStore';
import { isSessionConnected, isSimulatorMode, type BankFilter } from './types/mixer';

const BANKS: { id: BankFilter; label: string }[] = [
  { id: '1-16', label: '1–16' },
  { id: '17-32', label: '17–32' },
  { id: 'all', label: 'Todos' },
];

export function App() {
  const bank = useMixerStore((s) => s.bank);
  const setBank = useMixerStore((s) => s.setBank);
  const connectionState = useMixerStore((s) => s.connectionState);
  const session = useMixerStore((s) => s.session);

  useEffect(() => {
    let active = true;
    mixerClient.connect().catch(() => {
      // Connection state is reflected in the store
    });
    return () => {
      if (active) {
        active = false;
        void mixerClient.disconnect();
      }
    };
  }, []);

  const connected = isSessionConnected(session?.status);
  const simulator = isSimulatorMode(session?.mode);

  const handleStartSimulator = () => {
    void mixerClient.startSimulator().catch(() => {
      // Handled by session status
    });
  };

  return (
    <div className="console-shell">
      <header className="console-header">
        <div className="header-left">
          <span className="console-title">X32 MIXER</span>
          <span
            className={`status-pill ${
              connectionState === 'connected' ? 'is-online' : 'is-offline'
            }`}
          >
            {connectionState === 'connected'
              ? connected
                ? simulator
                  ? 'Simulador Ativo'
                  : session?.consoleModel ?? 'Conectado'
                : 'Hub Conectado (Desconectado da Mesa)'
              : connectionState === 'reconnecting'
                ? 'Reconectando...'
                : 'Desconectado'}
          </span>
          {connectionState === 'connected' && !connected && (
            <button
              type="button"
              className="simulator-btn"
              onClick={handleStartSimulator}
            >
              Ativar Simulador
            </button>
          )}
        </div>

        <nav className="bank-tabs" aria-label="Bancos de canais">
          {BANKS.map((item) => (
            <button
              key={item.id}
              type="button"
              className={`bank-tab ${bank === item.id ? 'is-active' : ''}`}
              aria-pressed={bank === item.id}
              onClick={() => setBank(item.id)}
            >
              {item.label}
            </button>
          ))}
        </nav>
      </header>

      <MixerBoard />
    </div>
  );
}

export default App;
