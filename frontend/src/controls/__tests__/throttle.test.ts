import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ParameterEchoLock } from '../ParameterEchoLock';
import { createThrottle } from '../throttle';

describe('createThrottle (CA-2)', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('emits at most once every 25ms during 5ms bursts and flushes final value', () => {
    const emitted: number[] = [];
    const throttled = createThrottle((v: number) => emitted.push(v), 25);

    for (let t = 0; t <= 200; t += 5) {
      throttled(t);
      if (t < 200) {
        vi.advanceTimersByTime(5);
      }
    }

    throttled.flush();

    // Over 200ms with 25ms interval: max 9-10 emissions (leading + 25ms ticks + flush)
    expect(emitted.length).toBeLessThanOrEqual(10);
    expect(emitted[0]).toBe(0);
    expect(emitted[emitted.length - 1]).toBe(200);
  });
});

describe('ParameterEchoLock', () => {
  it('locks during drag and holds grace window after release', () => {
    const lock = new ParameterEchoLock(150);
    lock.lock('ch:1:fader');
    expect(lock.isLocked('ch:1:fader', 1000)).toBe(true);

    lock.release('ch:1:fader', 1000);
    expect(lock.isLocked('ch:1:fader', 1100)).toBe(true);
    expect(lock.isLocked('ch:1:fader', 1150)).toBe(false);
  });
});
