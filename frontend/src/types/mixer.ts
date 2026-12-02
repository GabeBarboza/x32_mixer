export type ConsoleMode = 'Real' | 'Simulator' | 0 | 1;

export type ConnectionStatus =
  | 'Disconnected'
  | 'Connecting'
  | 'Connected'
  | 'Reconnecting'
  | 'Error'
  | 0
  | 1
  | 2
  | 3;

export interface ConsoleSession {
  mode: ConsoleMode;
  status: ConnectionStatus;
  ipAddress: string;
  port: number;
  consoleModel: string | null;
  firmwareVersion: string | null;
  anySoloActive: boolean;
  lastActivityUtc: string;
  errorMessage: string | null;
}

export interface ChannelStripState {
  index: number; // 1..32
  name: string;
  color: number; // 0..15
  fader: number; // 0..1
  faderDb: number;
  pan: number; // 0..1
  muted: boolean;
  solo: boolean;
}

export interface MasterStripState {
  name: string;
  fader: number; // 0..1
  faderDb: number;
  pan: number; // 0..1
  muted: boolean;
}

export interface MeterFrame {
  timestampMs: number;
  channels: number[];
  mainLeft: number;
  mainRight: number;
}

export interface MixerStateSnapshot {
  session: ConsoleSession;
  channels: ChannelStripState[];
  master: MasterStripState;
}

export type BankFilter = '1-16' | '17-32' | 'all';

export function isSessionConnected(status: ConnectionStatus | undefined): boolean {
  return status === 'Connected' || status === 2;
}

export function isSimulatorMode(mode: ConsoleMode | undefined): boolean {
  return mode === 'Simulator' || mode === 1;
}
