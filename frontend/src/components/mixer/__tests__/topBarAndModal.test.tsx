import { act, cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { mixerClient } from '../../../realtime/mixerClient';
import { useMixerStore } from '../../../store/mixerStore';
import type { ConsoleSession } from '../../../types/mixer';
import { ConnectionBanner } from '../ConnectionBanner';
import { ConnectionModal } from '../ConnectionModal';
import { MixerBoard } from '../MixerBoard';
import { TopBar } from '../TopBar';

function makeSession(overrides: Partial<ConsoleSession> = {}): ConsoleSession {
  return {
    mode: 'Real',
    status: 'Connected',
    ipAddress: '192.168.1.50',
    port: 10023,
    consoleModel: 'X32',
    firmwareVersion: '4.06',
    anySoloActive: false,
    lastActivityUtc: '2026-01-01T00:00:00Z',
    errorMessage: null,
    ...overrides,
  };
}

describe('TopBar, ConnectionBanner & ConnectionModal (H-008)', () => {
  beforeEach(() => {
    useMixerStore.setState({
      session: makeSession(),
      connectionState: 'connected',
      bank: 'all',
    });
  });

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
  });

  it('CA-1: CLEAR SOLO stays disabled when anySoloActive is false, lights up when active, and calls mixerClient.clearSolo()', () => {
    const clearSoloSpy = vi.spyOn(mixerClient, 'clearSolo').mockResolvedValue();

    render(<TopBar onOpenConnectionModal={() => {}} />);

    const clearBtn = screen.getByRole('button', { name: 'CLEAR SOLO' });
    expect(clearBtn).toBeDisabled();
    expect(clearBtn.className).not.toContain('is-active');

    act(() => {
      useMixerStore.getState().applySessionUpdate(makeSession({ anySoloActive: true }));
    });
    expect(clearBtn).not.toBeDisabled();
    expect(clearBtn.className).toContain('is-active');

    fireEvent.click(clearBtn);
    expect(clearSoloSpy).toHaveBeenCalledTimes(1);

    act(() => {
      useMixerStore.getState().applySessionUpdate(makeSession({ anySoloActive: false }));
    });
    expect(clearBtn).toBeDisabled();
    expect(clearBtn.className).not.toContain('is-active');
  });

  it('CA-2: validates IP/port and keeps modal open with friendly error on timeout while allowing Simulator', async () => {
    const fetchMock = vi.fn().mockImplementation((url: string) => {
      if (url === '/api/connections') {
        return Promise.resolve(
          new Response(JSON.stringify([]), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          }),
        );
      }
      if (url === '/api/session/connect') {
        return Promise.resolve(
          new Response(
            JSON.stringify({ message: 'Console não respondeu em 10.0.0.99:10023' }),
            {
              status: 504,
              headers: { 'Content-Type': 'application/json' },
            },
          ),
        );
      }
      return Promise.reject(new Error('Unexpected URL'));
    });
    vi.stubGlobal('fetch', fetchMock);

    const onClose = vi.fn();
    render(<ConnectionModal isOpen={true} onClose={onClose} />);

    // Empty IP validation
    fireEvent.click(screen.getByRole('button', { name: 'Conectar' }));
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Informe o endereço IP da console.',
    );

    // Timeout error from backend
    fireEvent.change(screen.getByLabelText('Endereço IP'), {
      target: { value: '10.0.0.99' },
    });
    fireEvent.change(screen.getByLabelText('Porta UDP'), {
      target: { value: '10023' },
    });
    fireEvent.click(screen.getByRole('button', { name: 'Conectar' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Console não respondeu em 10.0.0.99:10023',
    );
    expect(onClose).not.toHaveBeenCalled();
    expect(
      screen.getByRole('button', { name: 'Ativar Modo Simulador' }),
    ).not.toBeDisabled();
  });

  it('CA-3: lists saved connections sorted by lastConnectedUtc, connects on click, and removes on delete', async () => {
    const saved = [
      {
        id: 'conn-old',
        label: 'Sala B',
        ipAddress: '192.168.1.20',
        port: 10023,
        consoleModel: 'M32',
        firmwareVersion: '4.06',
        lastConnectedUtc: '2026-01-01T10:00:00Z',
      },
      {
        id: 'conn-new',
        label: 'FOH Principal',
        ipAddress: '192.168.1.10',
        port: 10023,
        consoleModel: 'X32',
        firmwareVersion: '4.06',
        lastConnectedUtc: '2026-01-02T10:00:00Z',
      },
    ];

    const fetchMock = vi.fn().mockImplementation((url: string, init?: RequestInit) => {
      if (url === '/api/connections' && init?.method === 'GET') {
        return Promise.resolve(
          new Response(JSON.stringify(saved), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          }),
        );
      }
      if (url === '/api/connections/conn-old' && init?.method === 'DELETE') {
        return Promise.resolve(new Response(null, { status: 204 }));
      }
      if (url === '/api/session/connect' && init?.method === 'POST') {
        return Promise.resolve(
          new Response(JSON.stringify(makeSession({ ipAddress: '192.168.1.10' })), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          }),
        );
      }
      return Promise.reject(new Error(`Unexpected call: ${url}`));
    });
    vi.stubGlobal('fetch', fetchMock);

    const onClose = vi.fn();
    render(<ConnectionModal isOpen={true} onClose={onClose} />);

    const firstItem = await screen.findByText('FOH Principal');
    const secondItem = screen.getByText('Sala B');
    // FOH Principal (newer) should appear before Sala B (older)
    expect(
      firstItem.compareDocumentPosition(secondItem) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    // Remove Sala B
    fireEvent.click(screen.getByRole('button', { name: 'Remover Sala B' }));
    await waitFor(() => {
      expect(screen.queryByText('Sala B')).not.toBeInTheDocument();
    });

    // Click FOH Principal to connect
    fireEvent.click(firstItem);
    await waitFor(() => {
      expect(onClose).toHaveBeenCalledTimes(1);
    });
  });

  it('CA-4: clicking Ativar Modo Simulador calls /api/session/simulator, closes modal, and shows Simulador badge', async () => {
    const simSession = makeSession({
      mode: 'Simulator',
      status: 'Connected',
      consoleModel: 'X32 Simulator',
    });

    const fetchMock = vi.fn().mockImplementation((url: string) => {
      if (url === '/api/connections') {
        return Promise.resolve(
          new Response(JSON.stringify([]), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          }),
        );
      }
      if (url === '/api/session/simulator') {
        return Promise.resolve(
          new Response(JSON.stringify(simSession), {
            status: 200,
            headers: { 'Content-Type': 'application/json' },
          }),
        );
      }
      return Promise.reject(new Error(`Unexpected URL: ${url}`));
    });
    vi.stubGlobal('fetch', fetchMock);

    const onClose = vi.fn();
    render(
      <>
        <TopBar onOpenConnectionModal={() => {}} />
        <ConnectionModal isOpen={true} onClose={onClose} />
      </>,
    );

    fireEvent.click(screen.getByRole('button', { name: 'Ativar Modo Simulador' }));

    await waitFor(() => {
      expect(onClose).toHaveBeenCalledTimes(1);
    });
    expect(screen.getByText('Simulador')).toBeInTheDocument();
  });

  it('CA-5: shows non-destructive ConnectionBanner when session.status is Reconnecting without unmounting ChannelStrips', () => {
    useMixerStore.setState({
      session: makeSession({ status: 'Reconnecting' }),
      connectionState: 'reconnecting',
    });

    render(
      <>
        <ConnectionBanner onOpenConnectionModal={() => {}} />
        <MixerBoard />
      </>,
    );

    expect(screen.getByRole('status')).toHaveTextContent(
      'Conexão perdida. Tentando reconectar automaticamente...',
    );
    expect(
      screen.getByRole('button', { name: 'Trocar Mesa / Simulador' }),
    ).toBeInTheDocument();
    expect(screen.getByTestId('channel-strip-1')).toBeInTheDocument();
    expect(screen.getByText('MASTER')).toBeInTheDocument();
  });
});
