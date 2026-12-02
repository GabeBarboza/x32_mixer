import { useEffect, useRef } from 'react';
import { MeterBufferStore, meterBufferStore } from './MeterBufferStore';
import { CLIP_HEIGHT_PX, drawMeterBar, meterRafLoop } from './vuRenderer';

export interface VuMeterCanvasProps {
  channelIndex: number;
  store?: MeterBufferStore;
  width?: number;
  height?: number;
  className?: string;
}

export function VuMeterCanvas({
  channelIndex,
  store = meterBufferStore,
  width = 14,
  height = 180,
  className,
}: VuMeterCanvasProps) {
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

    const render = () => {
      ctx.clearRect(0, 0, width, height);
      drawMeterBar(
        ctx,
        0,
        0,
        width,
        height,
        store.channels[channelIndex] ?? 0,
        store.isMuted(channelIndex),
        store.isClipped(channelIndex),
      );
    };

    render();
    return meterRafLoop.subscribe(render);
  }, [channelIndex, store, width, height]);

  const handleClick = (e: React.MouseEvent<HTMLCanvasElement>) => {
    const rect = e.currentTarget.getBoundingClientRect();
    const y = e.clientY - rect.top;
    if (y <= CLIP_HEIGHT_PX + 6) {
      store.clearClip(channelIndex);
    }
  };

  return (
    <canvas
      ref={canvasRef}
      onClick={handleClick}
      style={{ width: `${width}px`, height: `${height}px`, display: 'block', cursor: 'pointer' }}
      className={className}
      aria-label={`VU Meter CH ${channelIndex + 1}`}
    />
  );
}
