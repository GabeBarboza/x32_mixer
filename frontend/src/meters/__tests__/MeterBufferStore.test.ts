import { describe, expect, it, vi } from 'vitest';
import { MeterBufferStore } from '../MeterBufferStore';
import { drawMeterBar } from '../vuRenderer';

describe('MeterBufferStore (CA-3)', () => {
  it('latches clip when val >= 0.99 until clearClip(channelIndex) is called', () => {
    const store = new MeterBufferStore();
    store.updateChannel(3, 0.995);
    expect(store.isClipped(3)).toBe(true);

    store.updateChannel(3, 0.1);
    expect(store.channels[3]).toBeCloseTo(0.1);
    expect(store.isClipped(3)).toBe(true);

    store.clearClip(3);
    expect(store.isClipped(3)).toBe(false);
  });

  it('draws grayscale gradient when muted is true', () => {
    const addColorStop = vi.fn();
    const ctx = {
      fillStyle: '',
      fillRect: vi.fn(),
      createLinearGradient: vi.fn(() => ({ addColorStop })),
    } as unknown as CanvasRenderingContext2D;

    drawMeterBar(ctx, 0, 0, 14, 180, 0.5, true, false);

    // Grayscale stops use #3f4652..#d1d5db, never green #16a34a
    const colors = addColorStop.mock.calls.map((c) => c[1]);
    expect(colors).toContain('#3f4652');
    expect(colors).not.toContain('#16a34a');
  });
});
