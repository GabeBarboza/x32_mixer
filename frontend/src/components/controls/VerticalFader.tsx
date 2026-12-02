import { useEffect, useMemo, useRef, useState } from 'react';
import { clamp01, FADER_NOMINAL, faderToDbString, quantizeFader } from '../../audio/x32Scale';
import { ParameterEchoLock, parameterEchoLock } from '../../controls/ParameterEchoLock';
import { createThrottle } from '../../controls/throttle';

export interface VerticalFaderProps {
  value: number;
  onChange: (value: number) => void;
  lockKey: string;
  echoLock?: ParameterEchoLock;
  variant?: 'channel' | 'master';
  height?: number;
  label?: string;
}

export function VerticalFader({
  value,
  onChange,
  lockKey,
  echoLock = parameterEchoLock,
  variant = 'channel',
  height = 180,
  label = 'Fader',
}: VerticalFaderProps) {
  const trackRef = useRef<HTMLDivElement | null>(null);
  const activePointerId = useRef<number | null>(null);
  const [dragging, setDragging] = useState(false);

  const throttledEmit = useMemo(() => createThrottle((v: number) => onChange(v), 25), [onChange]);

  useEffect(() => {
    return () => {
      throttledEmit.cancel();
    };
  }, [throttledEmit]);

  const computeValueFromClientY = (clientY: number): number => {
    const track = trackRef.current;
    if (!track) return value;
    const rect = track.getBoundingClientRect();
    if (rect.height <= 0) return value;
    const ratio = 1 - (clientY - rect.top) / rect.height;
    return quantizeFader(clamp01(ratio));
  };

  const handlePointerDown = (e: React.PointerEvent<HTMLDivElement>) => {
    if (e.button !== 0 && e.pointerType === 'mouse') return;
    e.currentTarget.setPointerCapture(e.pointerId);
    activePointerId.current = e.pointerId;
    setDragging(true);
    echoLock.lock(lockKey);
    const next = computeValueFromClientY(e.clientY);
    throttledEmit(next);
  };

  const handlePointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    if (activePointerId.current !== e.pointerId) return;
    const next = computeValueFromClientY(e.clientY);
    throttledEmit(next);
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
    onChange(FADER_NOMINAL);
    echoLock.release(lockKey);
  };

  const clamped = clamp01(value);
  const bottomPct = clamped * 100;
  const isMaster = variant === 'master';

  return (
    <div className="fader-wrapper">
      <div className="fader-db-readout">{faderToDbString(clamped)}</div>
      <div
        ref={trackRef}
        role="slider"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={1}
        aria-valuenow={Number(clamped.toFixed(4))}
        aria-valuetext={faderToDbString(clamped)}
        tabIndex={0}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={finishDrag}
        onPointerCancel={finishDrag}
        onDoubleClick={handleDoubleClick}
        className={`fader-track ${isMaster ? 'fader-track--master' : ''} ${dragging ? 'is-dragging' : ''}`}
        style={{ height: `${height}px`, touchAction: 'none' }}
      >
        <div className="fader-groove" />
        <div className="fader-zero-mark" style={{ bottom: '75%' }} title="0.0 dB" />
        <div className="fader-scale-mark" style={{ bottom: '50%' }} />
        <div className="fader-scale-mark" style={{ bottom: '25%' }} />
        <div
          className={`fader-cap ${isMaster ? 'fader-cap--master' : ''}`}
          style={{ bottom: `calc(${bottomPct}% - 14px)` }}
        >
          <div className="fader-cap-line" />
        </div>
      </div>
    </div>
  );
}
