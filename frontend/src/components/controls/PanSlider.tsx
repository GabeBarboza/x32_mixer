import { useEffect, useMemo, useRef, useState } from 'react';
import { clamp01, PAN_CENTER, panToLabel } from '../../audio/x32Scale';
import { ParameterEchoLock, parameterEchoLock } from '../../controls/ParameterEchoLock';
import { createThrottle } from '../../controls/throttle';

export interface PanSliderProps {
  value: number;
  onChange: (value: number) => void;
  lockKey: string;
  echoLock?: ParameterEchoLock;
  label?: string;
}

export function PanSlider({
  value,
  onChange,
  lockKey,
  echoLock = parameterEchoLock,
  label = 'PAN',
}: PanSliderProps) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activePointerId = useRef<number | null>(null);
  const [dragging, setDragging] = useState(false);

  const throttledEmit = useMemo(() => createThrottle((v: number) => onChange(v), 25), [onChange]);

  useEffect(() => {
    return () => {
      throttledEmit.cancel();
    };
  }, [throttledEmit]);

  const computeValueFromClientX = (clientX: number): number => {
    const track = trackRef.current;
    if (!track) return value;
    const rect = track.getBoundingClientRect();
    if (rect.width <= 0) return value;
    const ratio = (clientX - rect.left) / rect.width;
    const clamped = clamp01(ratio);
    // Snap to 101 steps (step 2 in [-100..+100])
    return Math.round(clamped * 100) / 100;
  };

  const handlePointerDown = (e: React.PointerEvent<HTMLDivElement>) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    e.currentTarget.setPointerCapture(e.pointerId);
    activePointerId.current = e.pointerId;
    setDragging(true);
    echoLock.lock(lockKey);
    throttledEmit(computeValueFromClientX(e.clientX));
  };

  const handlePointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    if (activePointerId.current !== e.pointerId) return;
    throttledEmit(computeValueFromClientX(e.clientX));
  };

  const finishDrag = (e: React.PointerEvent<HTMLDivElement>) => {
    if (activePointerId.current !== e.pointerId) return;
    activePointerId.current = null;
    setDragging(false);
    throttledEmit.flush();
    echoLock.release(lockKey);
  };

  const handleDoubleClick = () => {
    throttledEmit.cancel();
    echoLock.lock(lockKey);
    onChange(PAN_CENTER);
    echoLock.release(lockKey);
  };

  const clamped = clamp01(value);
  const leftPct = clamped * 100;

  return (
    <div className="pan-wrapper">
      <div className="pan-label">{panToLabel(clamped)}</div>
      <div
        ref={trackRef}
        role="slider"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={1}
        aria-valuenow={Number(clamped.toFixed(2))}
        aria-valuetext={panToLabel(clamped)}
        tabIndex={0}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={finishDrag}
        onPointerCancel={finishDrag}
        onDoubleClick={handleDoubleClick}
        className={`pan-track ${dragging ? 'is-dragging' : ''}`}
        style={{ touchAction: 'none' }}
      >
        <div className="pan-center-mark" />
        <div className="pan-thumb" style={{ left: `calc(${leftPct}% - 5px)` }} />
      </div>
    </div>
  );
}
