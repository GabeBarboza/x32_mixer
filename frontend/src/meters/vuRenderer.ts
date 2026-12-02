export const MIN_DBFS = -60;
export const MAX_DBFS = 0;
export const CLIP_HEIGHT_PX = 8;

export function linearToDbfs(val: number): number {
  if (val <= 0 || !Number.isFinite(val)) return -Infinity;
  return 20 * Math.log10(val);
}

export function dbfsToRatio(dbfs: number): number {
  if (!Number.isFinite(dbfs) || dbfs <= MIN_DBFS) return 0;
  if (dbfs >= MAX_DBFS) return 1;
  return (dbfs - MIN_DBFS) / (MAX_DBFS - MIN_DBFS);
}

export function drawMeterBar(
  ctx: CanvasRenderingContext2D,
  x: number,
  y: number,
  width: number,
  height: number,
  linearValue: number,
  muted: boolean,
  clipped: boolean,
): void {
  // Background track
  ctx.fillStyle = '#0f1216';
  ctx.fillRect(x, y, width, height);

  const clipH = Math.min(CLIP_HEIGHT_PX, Math.floor(height * 0.1));
  const meterTop = y + clipH + 2;
  const meterHeight = Math.max(0, height - clipH - 2);

  // Clip indicator at top
  if (clipped) {
    ctx.fillStyle = '#ef4444';
    ctx.fillRect(x, y, width, clipH);
  } else {
    ctx.fillStyle = '#242933';
    ctx.fillRect(x, y, width, clipH);
  }

  const dbfs = linearToDbfs(linearValue);
  const ratio = dbfsToRatio(dbfs);
  const fillH = Math.round(meterHeight * ratio);

  if (fillH <= 0 || meterHeight <= 0) return;

  const fillY = meterTop + (meterHeight - fillH);

  if (muted) {
    // Attenuated grayscale when muted (still responds to pre-fader signal)
    const grad = ctx.createLinearGradient(0, meterTop + meterHeight, 0, meterTop);
    grad.addColorStop(0, '#3f4652');
    grad.addColorStop(0.7, '#6b7280');
    grad.addColorStop(0.9, '#9ca3af');
    grad.addColorStop(1, '#d1d5db');
    ctx.fillStyle = grad;
    ctx.fillRect(x, fillY, width, fillH);
    return;
  }

  // Active color zones:
  // -60..-18 dBFS (ratio 0..0.70): green
  // -18..-6 dBFS  (ratio 0.70..0.90): yellow
  // -6..-1 dBFS   (ratio 0.90..1.0): orange
  const grad = ctx.createLinearGradient(0, meterTop + meterHeight, 0, meterTop);
  grad.addColorStop(0, '#16a34a');
  grad.addColorStop(0.69, '#22c55e');
  grad.addColorStop(0.70, '#eab308');
  grad.addColorStop(0.89, '#facc15');
  grad.addColorStop(0.90, '#f97316');
  grad.addColorStop(1, '#fb923c');

  ctx.fillStyle = grad;
  ctx.fillRect(x, fillY, width, fillH);
}

type RenderCallback = () => void;

class MeterRafLoop {
  private readonly callbacks = new Set<RenderCallback>();
  private rafId: number | null = null;

  subscribe(cb: RenderCallback): () => void {
    this.callbacks.add(cb);
    if (this.rafId === null && typeof requestAnimationFrame !== 'undefined') {
      this.rafId = requestAnimationFrame(this.tick);
    }
    return () => {
      this.callbacks.delete(cb);
      if (this.callbacks.size === 0 && this.rafId !== null) {
        cancelAnimationFrame(this.rafId);
        this.rafId = null;
      }
    };
  }

  private tick = () => {
    for (const cb of this.callbacks) {
      cb();
    }
    if (this.callbacks.size > 0) {
      this.rafId = requestAnimationFrame(this.tick);
    } else {
      this.rafId = null;
    }
  };
}

export const meterRafLoop = new MeterRafLoop();
