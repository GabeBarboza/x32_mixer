import { useEffect, useRef } from 'react';
import { MeterBufferStore, meterBufferStore } from './MeterBufferStore';
import { CLIP_HEIGHT_PX, drawMeterBar, meterRafLoop } from './vuRenderer';

export interface MasterVuMeterCanvasProps {
  store?: MeterBufferStore;
  width?: number;
  height?: number;
  className?: string;
}

export function MasterVuMeterCanvas({
  store = meterBufferStore,
  width = 28,
  height = 200,
  className,
}: MasterVuMeterCanvasProps) {
  const canvasRef = useRef<HTMLCanvasElement | null>(null);

  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    const dpr = typeof window !== 'undefined' ? window.devicePixelRatio || 1 : 1;
    canvas.width = Math.round(width * dpr);
    canvas.height = Math.round(height * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);

    const gap = 2;
    const barWidth = Math.floor((width - gap) / 2);

    const render = () => {
      ctx.clearRect(0, 0, width, height);
      drawMeterBar(
        ctx,
        0,
        0,
        barWidth,
        height,
        store.mainLeft,
        store.mainMuted,
        store.mainLeftClipped,
      );
      drawMeterBar(
        ctx,
        barWidth + gap,
        0,
        barWidth,
        height,
        store.mainRight,
        store.mainMuted,
        store.mainRightClipped,
      );
    };

    render();
    return meterRafLoop.subscribe(render);
  }, [store, width, height]);

  const handleClick = (e: React.MouseEvent<HTMLCanvasElement>) => {
    const rect = e.currentTarget.getBoundingClientRect();
    const y = e.clientY - rect.top;
    if (y <= CLIP_HEIGHT_PX + 6) {
      store.clearMainClip();
    }
  };

  return (
    <canvas
      ref={canvasRef}
      onClick={handleClick}
      style={{ width: `${width}px`, height: `${height}px`, display: 'block', cursor: 'pointer' }}
      className={className}
      aria-label="Master L/R VU Meter"
    />
  );
}
