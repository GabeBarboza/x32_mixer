export class ParameterEchoLock {
  private readonly activeKeys = new Set<string>();
  private readonly graceUntil = new Map<string, number>();
  private readonly graceMs: number;

  constructor(graceMs = 150) {
    this.graceMs = graceMs;
  }

  lock(key: string): void {
    this.activeKeys.add(key);
    this.graceUntil.delete(key);
  }

  release(key: string, now = Date.now()): void {
    this.activeKeys.delete(key);
    this.graceUntil.set(key, now + this.graceMs);
  }

  isLocked(key: string, now = Date.now()): boolean {
    if (this.activeKeys.has(key)) return true;
    const until = this.graceUntil.get(key);
    if (until === undefined) return false;
    if (now < until) return true;
    this.graceUntil.delete(key);
    return false;
  }

  clear(): void {
    this.activeKeys.clear();
    this.graceUntil.clear();
  }
}

export const parameterEchoLock = new ParameterEchoLock(150);
