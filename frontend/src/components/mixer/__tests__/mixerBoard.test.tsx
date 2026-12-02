import { fireEvent, render, screen } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { getX32Color } from '../../../audio/x32Colors';
import { parameterEchoLock } from '../../../controls/ParameterEchoLock';
import { meterBufferStore } from '../../../meters/MeterBufferStore';
import { useMixerStore } from '../../../store/mixerStore';
import { App } from '../../../App';

vi.mock('../../../realtime/mixerClient', () => ({
  mixerClient: {
    connect: vi.fn().mockResolvedValue(undefined),
    disconnect: vi.fn().mockResolvedValue(undefined),
    setChannelFader: vi.fn((idx: number, val: number) => {
      useMixerStore.getState().setChannelFaderLocal(idx, val);
    }),
    setChannelPan: vi.fn((idx: number, val: number) => {
      useMixerStore.getState().setChannelPanLocal(idx, val);
    }),
    setChannelMute: vi.fn((idx: number, muted: boolean) => {
      useMixerStore.getState().setChannelMuteLocal(idx, muted);
    }),
    setChannelSolo: vi.fn((idx: number, solo: boolean) => {
      useMixerStore.getState().setChannelSoloLocal(idx, solo);
    }),
    setMasterFader: vi.fn((val: number) => {
      useMixerStore.getState().setMasterFaderLocal(val);
    }),
    setMasterMute: vi.fn((muted: boolean) => {
      useMixerStore.getState().setMasterMuteLocal(muted);
    }),
    startSimulator: vi.fn().mockResolvedValue(undefined),
  },
}));

describe('MixerBoard & MixerStore (H-006)', () => {
  beforeEach(() => {
    parameterEchoLock.clear();
    useMixerStore.setState({ bank: 'all', connectionState: 'connected' });
    useMixerStore.getState().applySnapshot({
      session: {
        mode: 'Simulator',
        status: 'Connected',
        ipAddress: '127.0.0.1',
        port: 10023,
        consoleModel: 'X32-SIM',
        firmwareVersion: '4.09',
        anySoloActive: false,
        lastActivityUtc: new Date().toISOString(),
        errorMessage: null,
      },
      channels: Array.from({ length: 32 }, (_, i) => ({
        index: i + 1,
        name: i === 0 ? 'Kick' : '',
        color: i === 0 ? 1 : (i % 7) + 1,
        fader: 0.75,
        faderDb: 0,
        pan: 0.5,
        muted: false,
        solo: false,
      })),
      master: {
        name: 'MASTER',
        fader: 0.75,
        faderDb: 0,
        pan: 0.5,
        muted: false,
      },
    });
  });

  it('renders 32 channel strips with custom name or CH N fallback, X32 color, and fixed Master strip', () => {
    render(<App />);

    for (let i = 1; i <= 32; i++) {
      expect(screen.getByTestId(`channel-strip-${i}`)).toBeInTheDocument();
    }
    expect(screen.getByTestId('master-strip')).toBeInTheDocument();

    expect(screen.getByTestId('channel-scribble-1')).toHaveTextContent('Kick');
    expect(screen.getByTestId('channel-scribble-3')).toHaveTextContent('CH 3');

    const ch1Color = getX32Color(1);
    expect(screen.getByTestId('channel-scribble-1')).toHaveStyle({
      backgroundColor: ch1Color.bg,
    });
  });

  it('filters channels by bank 1-16, 17-32, and Todos while keeping Master visible', () => {
    render(<App />);

    fireEvent.click(screen.getByRole('button', { name: '1–16' }));
    expect(screen.getByTestId('channel-strip-1')).toBeInTheDocument();
    expect(screen.queryByTestId('channel-strip-17')).not.toBeInTheDocument();
    expect(screen.getByTestId('master-strip')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: '17–32' }));
    expect(screen.queryByTestId('channel-strip-1')).not.toBeInTheDocument();
    expect(screen.getByTestId('channel-strip-17')).toBeInTheDocument();
    expect(screen.getByTestId('channel-strip-32')).toBeInTheDocument();
    expect(screen.getByTestId('master-strip')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Todos' }));
    expect(screen.getByTestId('channel-strip-1')).toBeInTheDocument();
    expect(screen.getByTestId('channel-strip-32')).toBeInTheDocument();
  });

  it('syncs mute state to MeterBufferStore and respects ParameterEchoLock on incoming updates', () => {
    parameterEchoLock.lock('ch:1:fader');

    useMixerStore.getState().setChannelFaderLocal(0, 0.9);
    useMixerStore.getState().applyChannelUpdate({
      index: 1,
      name: 'Kick',
      color: 1,
      fader: 0.25,
      faderDb: -30,
      pan: 0.75,
      muted: true,
      solo: true,
    });

    const ch1 = useMixerStore.getState().channels[0];
    expect(ch1.fader).toBe(0.9);
    expect(ch1.pan).toBe(0.75);
    expect(ch1.muted).toBe(true);
    expect(ch1.solo).toBe(true);
    expect(meterBufferStore.isMuted(0)).toBe(true);
  });
});
