import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import { createThrottle } from '../controls/throttle';
import { meterBufferStore } from '../meters/MeterBufferStore';
import { useMixerStore } from '../store/mixerStore';
import type {
  ChannelStripState,
  ConsoleSession,
  MasterStripState,
  MeterFrame,
  MixerStateSnapshot,
} from '../types/mixer';

class MixerClient {
  private connection: HubConnection | null = null;
  private startPromise: Promise<void> | null = null;

  private readonly sendChannelFaderThrottled = createThrottle((ch: number, value: number) => {
    void this.invoke('SetChannelFader', ch, value);
  }, 25);

  private readonly sendChannelPanThrottled = createThrottle((ch: number, value: number) => {
    void this.invoke('SetChannelPan', ch, value);
  }, 25);

  private readonly sendMasterFaderThrottled = createThrottle((value: number) => {
    void this.invoke('SetMasterFader', value);
  }, 25);

  async connect(): Promise<void> {
    if (this.connection && this.connection.state === HubConnectionState.Connected) {
      return;
    }
    if (this.startPromise) {
      return this.startPromise;
    }

    const store = useMixerStore.getState();
    store.setConnectionState('connecting');

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/mixer')
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('StateSnapshot', (snapshot: MixerStateSnapshot) => {
      useMixerStore.getState().applySnapshot(snapshot);
    });

    connection.on('ChannelUpdated', (channel: ChannelStripState) => {
      useMixerStore.getState().applyChannelUpdate(channel);
    });

    connection.on('MasterUpdated', (master: MasterStripState) => {
      useMixerStore.getState().applyMasterUpdate(master);
    });

    connection.on('SessionUpdated', (session: ConsoleSession) => {
      useMixerStore.getState().applySessionUpdate(session);
    });

    // Critical: MeterFrame writes directly to MeterBufferStore without triggering React state updates
    connection.on('MeterFrame', (frame: MeterFrame) => {
      meterBufferStore.updateFrame(frame.channels, frame.mainLeft, frame.mainRight);
    });

    connection.onreconnecting(() => {
      useMixerStore.getState().setConnectionState('reconnecting');
    });

    connection.onreconnected(() => {
      useMixerStore.getState().setConnectionState('connected');
    });

    connection.onclose(() => {
      useMixerStore.getState().setConnectionState('disconnected');
    });

    this.connection = connection;

    this.startPromise = connection
      .start()
      .then(() => {
        useMixerStore.getState().setConnectionState('connected');
      })
      .catch((err) => {
        useMixerStore.getState().setConnectionState('disconnected');
        throw err;
      })
      .finally(() => {
        this.startPromise = null;
      });

    return this.startPromise;
  }

  async disconnect(): Promise<void> {
    this.sendChannelFaderThrottled.cancel();
    this.sendChannelPanThrottled.cancel();
    this.sendMasterFaderThrottled.cancel();

    if (this.connection) {
      const conn = this.connection;
      this.connection = null;
      await conn.stop();
      useMixerStore.getState().setConnectionState('disconnected');
    }
  }

  private async invoke(method: string, ...args: unknown[]): Promise<void> {
    if (!this.connection || this.connection.state !== HubConnectionState.Connected) {
      return;
    }
    try {
      await this.connection.invoke(method, ...args);
    } catch {
      // Transport errors are surfaced via connection lifecycle events
    }
  }

  setChannelFader(index0: number, value: number): void {
    useMixerStore.getState().setChannelFaderLocal(index0, value);
    this.sendChannelFaderThrottled(index0 + 1, value);
  }

  setChannelPan(index0: number, value: number): void {
    useMixerStore.getState().setChannelPanLocal(index0, value);
    this.sendChannelPanThrottled(index0 + 1, value);
  }

  setChannelMute(index0: number, muted: boolean): void {
    useMixerStore.getState().setChannelMuteLocal(index0, muted);
    void this.invoke('SetChannelMute', index0 + 1, muted);
  }

  setChannelSolo(index0: number, solo: boolean): void {
    useMixerStore.getState().setChannelSoloLocal(index0, solo);
    void this.invoke('SetChannelSolo', index0 + 1, solo);
  }

  setChannelName(index0: number, name: string): void {
    useMixerStore.getState().setChannelNameLocal(index0, name);
    void this.invoke('SetChannelName', index0 + 1, name);
  }

  setMasterFader(value: number): void {
    useMixerStore.getState().setMasterFaderLocal(value);
    this.sendMasterFaderThrottled(value);
  }

  setMasterMute(muted: boolean): void {
    useMixerStore.getState().setMasterMuteLocal(muted);
    void this.invoke('SetMasterMute', muted);
  }

  clearSolo(): Promise<void> {
    return this.invoke('ClearSolo');
  }

  async startSimulator(): Promise<void> {
    const response = await fetch('/api/session/simulator', { method: 'POST' });
    if (!response.ok) {
      throw new Error(`Failed to start simulator (${response.status})`);
    }
  }
}

export const mixerClient = new MixerClient();
