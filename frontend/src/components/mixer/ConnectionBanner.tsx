import { useMixerStore } from '../../store/mixerStore';

export interface ConnectionBannerProps {
  onOpenConnectionModal: () => void;
}

export function ConnectionBanner({ onOpenConnectionModal }: ConnectionBannerProps) {
  const connectionState = useMixerStore((s) => s.connectionState);
  const sessionStatus = useMixerStore((s) => s.session?.status);

  const isReconnecting =
    sessionStatus === 'Reconnecting' || connectionState === 'reconnecting';

  if (!isReconnecting) {
    return null;
  }

  return (
    <div className="connection-banner" role="status" aria-live="polite">
      <span className="connection-banner-text">
        Conexão perdida. Tentando reconectar automaticamente...
      </span>
      <button
        type="button"
        className="connection-banner-btn"
        onClick={onOpenConnectionModal}
      >
        Trocar Mesa / Simulador
      </button>
    </div>
  );
}
