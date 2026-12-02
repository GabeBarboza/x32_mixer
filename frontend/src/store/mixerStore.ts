import { create } from 'zustand';
import { FADER_NOMINAL, PAN_CENTER, faderToDb } from '../audio/x32Scale';
import { parameterEchoLock } from '../controls/ParameterEchoLock';
import { CHANNEL_COUNT, meterBufferStore } from '../meters/MeterBufferStore';
import type {
  BankFilter,
  ChannelStripState,
  ConsoleSession,
  MasterStripState,
  MixerStateSnapshot,
} from '../types/mixer';

export type HubConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting';

function createDefaultChannels(): ChannelStripState[] {
  return Array.from({ length: CHANNEL_COUNT }, (_, i) => ({
    index: i + 1,
    name: '',
    color: (i % 7) + 1,
    fader: FADER_NOMINAL,
    faderDb: faderToDb(FADER_NOMINAL),
    pan: PAN_CENTER,
    muted: false,
    solo: false,
  }));
}

function createDefaultMaster(): MasterStripState {
  return {
    name: 'MASTER',
    fader: FADER_NOMINAL,
    faderDb: faderToDb(FADER_NOMINAL),
    pan: PAN_CENTER,
    muted: false,
  };
}

export interface MixerStoreState {
  session: ConsoleSession | null;
  connectionState: HubConnectionState;
  channels: ChannelStripState[];
  master: MasterStripState;
  bank: BankFilter;

  setBank: (bank: BankFilter) => void;
  setConnectionState: (state: HubConnectionState) => void;

  applySnapshot: (snapshot: MixerStateSnapshot) => void;
  applyChannelUpdate: (channel: ChannelStripState) => void;
  applyMasterUpdate: (master: MasterStripState) => void;
  applySessionUpdate: (session: ConsoleSession) => void;

  setChannelFaderLocal: (index: number, fader: number) => void;
  setChannelPanLocal: (index: number, pan: number) => void;
  setChannelMuteLocal: (index: number, muted: boolean) => void;
  setChannelSoloLocal: (index: number, solo: boolean) => void;
  setChannelNameLocal: (index: number, name: string) => void;
  setMasterFaderLocal: (fader: number) => void;
  setMasterMuteLocal: (muted: boolean) => void;
}

export const useMixerStore = create<MixerStoreState>((set) => ({
  session: null,
  connectionState: 'disconnected',
  channels: createDefaultChannels(),
  master: createDefaultMaster(),
  bank: 'all',

  setBank: (bank) => set({ bank }),
  setConnectionState: (connectionState) => set({ connectionState }),

  applySnapshot: (snapshot) => {
    const nextChannels = createDefaultChannels();
    for (const ch of snapshot.channels) {
      const idx = ch.index - 1;
      if (idx >= 0 && idx < CHANNEL_COUNT) {
        nextChannels[idx] = ch;
        meterBufferStore.setChannelMuted(idx, ch.muted);
      }
    }
    meterBufferStore.setMainMuted(snapshot.master.muted);
    set({
      session: snapshot.session,
      channels: nextChannels,
      master: snapshot.master,
    });
  },

  applyChannelUpdate: (incoming) =>
    set((state) => {
      const idx = incoming.index - 1;
      if (idx < 0 || idx >= CHANNEL_COUNT) return state;

      const current = state.channels[idx];
      const faderLocked = parameterEchoLock.isLocked(`ch:${incoming.index}:fader`);
      const panLocked = parameterEchoLock.isLocked(`ch:${incoming.index}:pan`);

      const merged: ChannelStripState = {
        ...incoming,
        fader: faderLocked ? current.fader : incoming.fader,
        faderDb: faderLocked ? current.faderDb : incoming.faderDb,
        pan: panLocked ? current.pan : incoming.pan,
      };

      meterBufferStore.setChannelMuted(idx, merged.muted);

      const nextChannels = state.channels.slice();
      nextChannels[idx] = merged;
      return { channels: nextChannels };
    }),

  applyMasterUpdate: (incoming) =>
    set((state) => {
      const faderLocked = parameterEchoLock.isLocked('master:fader');
      const merged: MasterStripState = {
        ...incoming,
        fader: faderLocked ? state.master.fader : incoming.fader,
        faderDb: faderLocked ? state.master.faderDb : incoming.faderDb,
      };
      meterBufferStore.setMainMuted(merged.muted);
      return { master: merged };
    }),

  applySessionUpdate: (session) => set({ session }),

  setChannelFaderLocal: (index, fader) =>
    set((state) => {
      if (index < 0 || index >= CHANNEL_COUNT) return state;
      const nextChannels = state.channels.slice();
      nextChannels[index] = {
        ...nextChannels[index],
        fader,
        faderDb: faderToDb(fader),
      };
      return { channels: nextChannels };
    }),

  setChannelPanLocal: (index, pan) =>
    set((state) => {
      if (index < 0 || index >= CHANNEL_COUNT) return state;
      const nextChannels = state.channels.slice();
      nextChannels[index] = { ...nextChannels[index], pan };
      return { channels: nextChannels };
    }),

  setChannelMuteLocal: (index, muted) =>
    set((state) => {
      if (index < 0 || index >= CHANNEL_COUNT) return state;
      meterBufferStore.setChannelMuted(index, muted);
      const nextChannels = state.channels.slice();
      nextChannels[index] = { ...nextChannels[index], muted };
      return { channels: nextChannels };
    }),

  setChannelSoloLocal: (index, solo) =>
    set((state) => {
      if (index < 0 || index >= CHANNEL_COUNT) return state;
      const nextChannels = state.channels.slice();
      nextChannels[index] = { ...nextChannels[index], solo };
      return { channels: nextChannels };
    }),

  setChannelNameLocal: (index, name) =>
    set((state) => {
      if (index < 0 || index >= CHANNEL_COUNT) return state;
      const nextChannels = state.channels.slice();
      nextChannels[index] = { ...nextChannels[index], name };
      return { channels: nextChannels };
    }),

  setMasterFaderLocal: (fader) =>
    set((state) => ({
      master: {
        ...state.master,
        fader,
        faderDb: faderToDb(fader),
      },
    })),

  setMasterMuteLocal: (muted) =>
    set((state) => {
      meterBufferStore.setMainMuted(muted);
      return {
        master: {
          ...state.master,
          muted,
        },
      };
    }),
}));
