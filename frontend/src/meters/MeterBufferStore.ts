export const CHANNEL_COUNT = 32;
export const CLIP_THRESHOLD = 0.99;

export class MeterBufferStore {
  readonly channels = new Float32Array(CHANNEL_COUNT);
  readonly muted = new Uint8Array(CHANNEL_COUNT);
  readonly clipped = new Uint8Array(CHANNEL_COUNT);

  mainLeft = 0;
  mainRight = 0;
  mainMuted = false;
  mainLeftClipped = false;
  mainRightClipped = false;

  updateChannel(index: number, value: number): void {
    if (index < 0 || index >= CHANNEL_COUNT) return;
    const v = Number.isFinite(value) ? Math.max(0, value) : 0;
    this.channels[index] = v;
    if (v >= CLIP_THRESHOLD) {
      this.clipped[index] = 1;
    }
  }

  updateMain(left: number, right: number): void {
    const l = Number.isFinite(left) ? Math.max(0, left) : 0;
    const r = Number.isFinite(right) ? Math.max(0, right) : 0;
    this.mainLeft = l;
    this.mainRight = r;
    if (l >= CLIP_THRESHOLD) this.mainLeftClipped = true;
    if (r >= CLIP_THRESHOLD) this.mainRightClipped = true;
  }

  updateFrame(channels: ArrayLike<number>, mainLeft: number, mainRight: number): void {
    const len = Math.min(channels.length, CHANNEL_COUNT);
    for (let i = 0; i < len; i++) {
      this.updateChannel(i, channels[i]);
    }
    this.updateMain(mainLeft, mainRight);
  }

  setChannelMuted(index: number, isMuted: boolean): void {
    if (index < 0 || index >= CHANNEL_COUNT) return;
    this.muted[index] = isMuted ? 1 : 0;
  }

  setMainMuted(isMuted: boolean): void {
    this.mainMuted = isMuted;
  }

  isClipped(index: number): boolean {
    if (index < 0 || index >= CHANNEL_COUNT) return false;
    return this.clipped[index] === 1;
  }

  isMuted(index: number): boolean {
    if (index < 0 || index >= CHANNEL_COUNT) return false;
    return this.muted[index] === 1;
  }

  clearClip(index: number): void {
    if (index < 0 || index >= CHANNEL_COUNT) return;
    this.clipped[index] = 0;
  }

  clearMainClip(): void {
    this.mainLeftClipped = false;
    this.mainRightClipped = false;
  }
}

export const meterBufferStore = new MeterBufferStore();
