import React, { useCallback } from 'react';
import { faderToDbString } from '../../audio/x32Scale';
import { MasterVuMeterCanvas } from '../../meters/MasterVuMeterCanvas';
import { mixerClient } from '../../realtime/mixerClient';
import { useMixerStore } from '../../store/mixerStore';
import { VerticalFader } from '../controls/VerticalFader';

export const MasterStrip = React.memo(function MasterStrip() {
  const master = useMixerStore((s) => s.master);

  const handleFaderChange = useCallback((value: number) => {
    mixerClient.setMasterFader(value);
  }, []);

  const handleToggleMute = useCallback(() => {
    mixerClient.setMasterMute(!master.muted);
  }, [master.muted]);

  const dbText = faderToDbString(master.fader);

  return (
    <aside className="master-strip" data-testid="master-strip" aria-label="Master L/R">
      <div className="strip-db" data-testid="master-db">
        {dbText}
      </div>

      <button
        type="button"
        className={`strip-mute-btn master-mute-btn ${master.muted ? 'is-muted' : ''}`}
        aria-pressed={master.muted}
        onClick={handleToggleMute}
      >
        MUTE
      </button>

      <div className="strip-meter-fader-row">
        <MasterVuMeterCanvas height={212} />
        <VerticalFader
          value={master.fader}
          onChange={handleFaderChange}
          lockKey="master:fader"
          label="MASTER Fader"
          variant="master"
          height={212}
        />
      </div>

      <div className="strip-footer">
        <div className="strip-badge master-badge">MASTER</div>
      </div>
    </aside>
  );
});
