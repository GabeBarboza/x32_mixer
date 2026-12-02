import { mixerClient } from '../../realtime/mixerClient';
import { useMixerStore } from '../../store/mixerStore';
import { isSessionConnected, isSimulatorMode, type BankFilter } from '../../types/mixer';

const BANKS: { id: BankFilter; label: string }[] = [
  { id: '1-16', label: '1–16' },
  { id: '17-32', label: '17–32' },
  { id: 'all', label: 'Todos' },
];

export interface TopBarProps {
  onOpenConnectionModal: () => void;
}

export function TopBar({ onOpenConnectionModal }: TopBarProps) {
  const bank = useMixerStore((s) => s.bank);
  const setBank = useMixerStore((s) => s.setBank);
  const connectionState = useMixerStore((s) => s.connectionState);
  const session = useMixerStore((s) => s.session);
  const channels = useMixerStore((s) => s.channels);

  const connected = isSessionConnected(session?.status);
  const simulator = isSimulatorMode(session?.mode);
  const reconnecting =
    connectionState === 'reconnecting' || session?.status === 'Reconnecting';
  const connecting =
    connectionState === 'connecting' ||
    session?.status === 'Connecting' ||
    session?.status === 1;

  const anySoloActive =
    Boolean(session?.anySoloActive) || channels.some((ch) => ch.solo);

  let statusLabel = 'Desconectado';
  let statusClass = 'is-offline';

  if (reconnecting) {
    statusLabel = 'Reconectando...';
    statusClass = 'is-reconnecting';
  } else if (connected) {
    if (simulator) {
      statusLabel = 'Simulador';
      statusClass = 'is-simulator';
    } else {
      const details = [session?.consoleModel, session?.firmwareVersion]
        .filter(Boolean)
        .join(' · ');
      statusLabel = details ? `Conectado · ${details}` : 'Conectado';
      statusClass = 'is-online';
    }
  } else if (connecting) {
    statusLabel = 'Conectando...';
    statusClass = 'is-connecting';
  }

  const handleClearSolo = () => {
    if (!anySoloActive) return;
    void mixerClient.clearSolo().catch(() => {
      // Handled by session/hub state
    });
  };

  return (
    <header className="console-header top-bar">
      <div className="header-left">
        <span className="console-title">X32 MIXER</span>
        <button
          type="button"
          className={`status-pill status-btn ${statusClass}`}
          onClick={onOpenConnectionModal}
          title="Abrir configurações de conexão"
        >
          <span className="status-dot" aria-hidden="true" />
          <span>{statusLabel}</span>
        </button>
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

      <div className="header-right">
        <button
          type="button"
          className={`clear-solo-btn ${anySoloActive ? 'is-active' : ''}`}
          disabled={!anySoloActive}
          aria-pressed={anySoloActive}
          onClick={handleClearSolo}
        >
          CLEAR SOLO
        </button>
      </div>
    </header>
  );
}
