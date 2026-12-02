export interface ThrottledFn<T extends unknown[]> {
  (...args: T): void;
  flush: () => void;
  cancel: () => void;
}

/**
 * Creates a leading+trailing throttle with `intervalMs` (default 25ms = max 40Hz)
 * and a `flush()` method to guarantee the final value is emitted on pointer release.
 */
export function createThrottle<T extends unknown[]>(
  fn: (...args: T) => void,
  intervalMs = 25,
): ThrottledFn<T> {
  let lastEmit = -Infinity;
  let timer: ReturnType<typeof setTimeout> | null = null;
  let pendingArgs: T | null = null;

  const invoke = (args: T) => {
    lastEmit = Date.now();
    pendingArgs = null;
    fn(...args);
  };

  const throttled = (...args: T) => {
    const now = Date.now();
    const elapsed = now - lastEmit;

    if (elapsed >= intervalMs) {
      if (timer !== null) {
        clearTimeout(timer);
        timer = null;
      }
      invoke(args);
      return;
    }

    pendingArgs = args;
    if (timer === null) {
      timer = setTimeout(() => {
        timer = null;
        if (pendingArgs !== null) {
          invoke(pendingArgs);
        }
      }, intervalMs - elapsed);
    }
  };

  throttled.flush = () => {
    if (timer !== null) {
      clearTimeout(timer);
      timer = null;
    }
    if (pendingArgs !== null) {
      invoke(pendingArgs);
    }
  };

  throttled.cancel = () => {
    if (timer !== null) {
      clearTimeout(timer);
      timer = null;
    }
    pendingArgs = null;
  };

  return throttled;
}
