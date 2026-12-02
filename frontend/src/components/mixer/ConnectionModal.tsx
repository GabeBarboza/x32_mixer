import { useEffect, useState, type FormEvent } from 'react';
import {
  connectConsole,
  deleteConnection,
  disconnectSession,
  listConnections,
  startSimulator,
  type SavedConnection,
} from '../../api/sessionApi';
import { useMixerStore } from '../../store/mixerStore';
import { isSessionConnected } from '../../types/mixer';

export interface ConnectionModalProps {
  isOpen: boolean;
  onClose: () => void;
}

export function ConnectionModal({ isOpen, onClose }: ConnectionModalProps) {
  const session = useMixerStore((s) => s.session);
  const applySessionUpdate = useMixerStore((s) => s.applySessionUpdate);

  const [label, setLabel] = useState('');
  const [ipAddress, setIpAddress] = useState('');
  const [port, setPort] = useState('10023');

  const [connections, setConnections] = useState<SavedConnection[]>([]);
  const [loadingConnections, setLoadingConnections] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const connected = isSessionConnected(session?.status);

  useEffect(() => {
    if (!isOpen) return;

    let cancelled = false;
    setErrorMessage(null);
    setLoadingConnections(true);

    listConnections()
      .then((items) => {
        if (!cancelled) {
          setConnections(items);
        }
      })
      .catch((err: unknown) => {
        if (!cancelled) {
          setErrorMessage(
            err instanceof Error
              ? err.message
              : 'Não foi possível carregar as conexões recentes.',
          );
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoadingConnections(false);
        }
      });

    return () => {
      cancelled = true;
    };
  }, [isOpen]);

  if (!isOpen) {
    return null;
  }

  const handleConnectSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setErrorMessage(null);

    const trimmedIp = ipAddress.trim();
    if (!trimmedIp) {
      setErrorMessage('Informe o endereço IP da console.');
      return;
    }

    const parsedPort = Number(port);
    if (!Number.isInteger(parsedPort) || parsedPort < 1 || parsedPort > 65535) {
      setErrorMessage('Porta UDP deve estar entre 1 e 65535.');
      return;
    }

    setSubmitting(true);
    try {
      const nextSession = await connectConsole({
        ipAddress: trimmedIp,
        port: parsedPort,
        label: label.trim() || undefined,
      });
      applySessionUpdate(nextSession);
      onClose();
    } catch (err: unknown) {
      setErrorMessage(
        err instanceof Error
          ? err.message
          : `Console não respondeu em ${trimmedIp}:${parsedPort}`,
      );
    } finally {
      setSubmitting(false);
    }
  };

  const handleConnectSaved = async (conn: SavedConnection) => {
    setErrorMessage(null);
    setSubmitting(true);
    try {
      const nextSession = await connectConsole({
        ipAddress: conn.ipAddress,
        port: conn.port,
        label: conn.label ?? undefined,
      });
      applySessionUpdate(nextSession);
      onClose();
    } catch (err: unknown) {
      setErrorMessage(
        err instanceof Error
          ? err.message
          : `Console não respondeu em ${conn.ipAddress}:${conn.port}`,
      );
    } finally {
      setSubmitting(false);
    }
  };

  const handleDeleteSaved = async (id: string) => {
    setErrorMessage(null);
    try {
      await deleteConnection(id);
      setConnections((prev) => prev.filter((item) => item.id !== id));
    } catch (err: unknown) {
      setErrorMessage(
        err instanceof Error ? err.message : 'Não foi possível remover a conexão.',
      );
    }
  };

  const handleStartSimulator = async () => {
    setErrorMessage(null);
    setSubmitting(true);
    try {
      const nextSession = await startSimulator();
      applySessionUpdate(nextSession);
      onClose();
    } catch (err: unknown) {
      setErrorMessage(
        err instanceof Error
          ? err.message
          : 'Não foi possível ativar o Modo Simulador.',
      );
    } finally {
      setSubmitting(false);
    }
  };

  const handleDisconnect = async () => {
    setErrorMessage(null);
    setSubmitting(true);
    try {
      const nextSession = await disconnectSession();
      if (nextSession) {
        applySessionUpdate(nextSession);
      } else if (session) {
        applySessionUpdate({ ...session, status: 'Disconnected' });
      }
      onClose();
    } catch (err: unknown) {
      setErrorMessage(
        err instanceof Error ? err.message : 'Não foi possível desconectar a sessão.',
      );
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div
      className="modal-backdrop"
      role="dialog"
      aria-modal="true"
      aria-labelledby="connection-modal-title"
    >
      <div className="connection-modal">
        <div className="modal-header">
          <h2 id="connection-modal-title" className="modal-title">
            Conectar à X32/M32
          </h2>
          <button
            type="button"
            className="modal-close-btn"
            onClick={onClose}
            aria-label="Fechar modal"
          >
            ✕
          </button>
        </div>

        {errorMessage && (
          <div className="modal-error" role="alert">
            {errorMessage}
          </div>
        )}

        <form className="modal-form" onSubmit={handleConnectSubmit} noValidate>
          <div className="form-field">
            <label htmlFor="conn-label">Rótulo (opcional)</label>
            <input
              id="conn-label"
              type="text"
              maxLength={40}
              placeholder="Ex.: FOH Igreja"
              value={label}
              onChange={(e) => setLabel(e.target.value)}
              disabled={submitting}
            />
          </div>

          <div className="form-row">
            <div className="form-field form-field-ip">
              <label htmlFor="conn-ip">Endereço IP</label>
              <input
                id="conn-ip"
                type="text"
                placeholder="192.168.1.50"
                value={ipAddress}
                onChange={(e) => setIpAddress(e.target.value)}
                disabled={submitting}
                required
              />
            </div>

            <div className="form-field form-field-port">
              <label htmlFor="conn-port">Porta UDP</label>
              <input
                id="conn-port"
                type="number"
                min={1}
                max={65535}
                value={port}
                onChange={(e) => setPort(e.target.value)}
                disabled={submitting}
              />
            </div>
          </div>

          <div className="modal-actions">
            <button
              type="submit"
              className="btn-primary"
              disabled={submitting}
            >
              {submitting ? 'Conectando...' : 'Conectar'}
            </button>

            <button
              type="button"
              className="btn-simulator"
              onClick={handleStartSimulator}
              disabled={submitting}
            >
              Ativar Modo Simulador
            </button>

            {connected && (
              <button
                type="button"
                className="btn-danger"
                onClick={handleDisconnect}
                disabled={submitting}
              >
                Desconectar
              </button>
            )}
          </div>
        </form>

        <section className="recent-connections" aria-label="Conexões Recentes">
          <h3 className="recent-title">Conexões Recentes</h3>
          {loadingConnections ? (
            <p className="recent-empty">Carregando conexões...</p>
          ) : connections.length === 0 ? (
            <p className="recent-empty">Nenhuma conexão salva.</p>
          ) : (
            <ul className="recent-list">
              {connections.map((conn) => (
                <li key={conn.id} className="recent-item">
                  <button
                    type="button"
                    className="recent-connect-btn"
                    onClick={() => handleConnectSaved(conn)}
                    disabled={submitting}
                  >
                    <span className="recent-name">
                      {conn.label || `${conn.ipAddress}:${conn.port}`}
                    </span>
                    <span className="recent-meta">
                      {conn.ipAddress}:{conn.port}
                      {conn.consoleModel ? ` · ${conn.consoleModel}` : ''}
                      {conn.firmwareVersion ? ` (${conn.firmwareVersion})` : ''}
                    </span>
                  </button>
                  <button
                    type="button"
                    className="recent-delete-btn"
                    onClick={() => handleDeleteSaved(conn.id)}
                    aria-label={`Remover ${conn.label || conn.ipAddress}`}
                    disabled={submitting}
                  >
                    Remover
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>
    </div>
  );
}
