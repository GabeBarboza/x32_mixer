import { useEffect, useState } from 'react';
import { getX32Color } from './audio/x32Colors';
import { FADER_NOMINAL, PAN_CENTER, sanitizeChannelName } from './audio/x32Scale';
import { PanSlider } from './components/controls/PanSlider';
import { VerticalFader } from './components/controls/VerticalFader';
import { MasterVuMeterCanvas } from './meters/MasterVuMeterCanvas';
import { CHANNEL_COUNT, meterBufferStore } from './meters/MeterBufferStore';
import { VuMeterCanvas } from './meters/VuMeterCanvas';

interface ChannelDemoState {
  fader: number;
  pan: number;
  muted: boolean;
  colorId: number;
}

const initialChannels: ChannelDemoState[] = Array.from({ length: CHANNEL_COUNT }, (_, i) => ({
  fader: FADER_NOMINAL,
  pan: PAN_CENTER,
  muted: false,
  colorId: (i % 7) + 1,
}));

export function App() {
  const [channels, setChannels] = useState<ChannelDemoState[]>(initialChannels);
  const [masterFader, setMasterFader] = useState(FADER_NOMINAL);
  const [masterMuted, setMasterMuted] = useState(false);

  // Synthetic 20 Hz meter generator exercising all 32 channels + Master L/R without React re-renders
  useEffect(() => {
    let phase = 0;
    const levels = new Float32Array(CHANNEL_COUNT);
    const id = setInterval(() => {
      phase += 0.18;
      let maxL = 0;
      let maxR = 0;
      for (let i = 0; i < CHANNEL_COUNT; i++) {
        const wave = 0.5 + 0.48 * Math.sin(phase + i * 0.35);
        const peak = i % 11 === 0 && Math.sin(phase * 0.5) > 0.96 ? 0.995 : wave * 0.85;
        levels[i] = peak;
        if (i % 2 === 0) maxL = Math.max(maxL, peak * 0.9);
        else maxR = Math.max(maxR, peak * 0.9);
      }
      meterBufferStore.updateFrame(levels, maxL, maxR);
    }, 50);
    return () => clearInterval(id);
  }, []);

  const updateChannel = (index: number, patch: Partial<ChannelDemoState>) => {
    setChannels((prev) => {
      const next = [...prev];
      next[index] = { ...next[index], ...patch };
      return next;
    });
  };

  const toggleMute = (index: number) => {
    const nextMuted = !channels[index].muted;
    meterBufferStore.setChannelMuted(index, nextMuted);
    updateChannel(index, { muted: nextMuted });
  };

  const toggleMasterMute = () => {
    const nextMuted = !masterMuted;
    meterBufferStore.setMainMuted(nextMuted);
    setMasterMuted(nextMuted);
  };

  return (
    <div className="console-shell">
      <header className="console-header">
        <span className="console-title">X32 MIXER — H-003 HARNESS</span>
        <span className="console-subtitle">32 VU Canvas @ 60fps (20Hz synthetic feed) • Multi-touch Fader/PAN</span>
      </header>
      <div className="console-body">
        <div className="channels-scroll">
          {channels.map((ch, idx) => {
            const color = getX32Color(ch.colorId);
            const name = sanitizeChannelName(`CH ${idx + 1}`, `CH ${idx + 1}`);
            return (
              <div key={idx} className="channel-strip">
                <div
                  className="strip-badge"
                  style={{ backgroundColor: color.bg, color: color.fg, border: `1px solid ${color.accent}` }}
                >
                  {name}
                </div>
                <button
                  type="button"
                  className={`strip-mute-btn ${ch.muted ? 'is-muted' : ''}`}
                  onClick={() => toggleMute(idx)}
                >
                  MUTE
                </button>
                <PanSlider
                  value={ch.pan}
                  onChange={(pan) => updateChannel(idx, { pan })}
                  lockKey={`ch:${idx + 1}:pan`}
                  label={`CH ${idx + 1} PAN`}
                />
                <div className="strip-meter-fader">
                  <VuMeterCanvas channelIndex={idx} height={180} />
                  <VerticalFader
                    value={ch.fader}
                    onChange={(fader) => updateChannel(idx, { fader })}
                    lockKey={`ch:${idx + 1}:fader`}
                    height={180}
                    label={`CH ${idx + 1} Fader`}
                  />
                </div>
              </div>
            );
          })}
        </div>

        <aside className="master-strip">
          <div className="strip-badge" style={{ backgroundColor: '#7f1d1d', color: '#fecaca' }}>
            {sanitizeChannelName('MASTER', 'MASTER')}
          </div>
          <button
            type="button"
            className={`strip-mute-btn ${masterMuted ? 'is-muted' : ''}`}
            onClick={toggleMasterMute}
          >
            MUTE
          </button>
          <div className="strip-meter-fader">
            <MasterVuMeterCanvas height={200} />
            <VerticalFader
              value={masterFader}
              onChange={setMasterFader}
              lockKey="master:fader"
              variant="master"
              height={200}
              label="Master Fader"
            />
          </div>
        </aside>
      </div>
    </div>
  );
}

export default App;
