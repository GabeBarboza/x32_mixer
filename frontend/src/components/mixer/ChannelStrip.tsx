import React, { useCallback } from 'react';
import { getX32Color } from '../../audio/x32Colors';
import { faderToDbString, sanitizeChannelName } from '../../audio/x32Scale';
import { VuMeterCanvas } from '../../meters/VuMeterCanvas';
import { mixerClient } from '../../realtime/mixerClient';
import { useMixerStore } from '../../store/mixerStore';
import { PanSlider } from '../controls/PanSlider';
import { VerticalFader } from '../controls/VerticalFader';

export interface ChannelStripProps {
  index: number; // 0-based (0..31)
}

export const ChannelStrip = React.memo(function ChannelStrip({ index }: ChannelStripProps) {
  const channel = useMixerStore((s) => s.channels[index]);

  const handleFaderChange = useCallback(
    (value: number) => {
      mixerClient.setChannelFader(index, value);
    },
    [index],
  );

  const handlePanChange = useCallback(
    (value: number) => {
      mixerClient.setChannelPan(index, value);
    },
    [index],
  );

  const handleToggleMute = useCallback(() => {
    mixerClient.setChannelMute(index, !channel.muted);
  }, [index, channel.muted]);

  const handleToggleSolo = useCallback(() => {
    mixerClient.setChannelSolo(index, !channel.solo);
  }, [index, channel.solo]);

  const color = getX32Color(channel.color);
  const displayName = sanitizeChannelName(channel.name, `CH ${channel.index}`);
  const dbText = faderToDbString(channel.fader);

  return (
    <div className="channel-strip" data-testid={`channel-strip-${channel.index}`}>
      <div className="strip-db" data-testid={`channel-db-${channel.index}`}>
        {dbText}
      </div>

      <PanSlider
        value={channel.pan}
        onChange={handlePanChange}
        lockKey={`ch:${channel.index}:pan`}
        label={`CH ${channel.index} PAN`}
      />

      <div className="strip-buttons-row">
        <button
          type="button"
          className={`strip-mute-btn ${channel.muted ? 'is-muted' : ''}`}
          aria-pressed={channel.muted}
          onClick={handleToggleMute}
        >
          MUTE
        </button>
        <button
          type="button"
          className={`strip-solo-btn ${channel.solo ? 'is-solo' : ''}`}
          aria-pressed={channel.solo}
          onClick={handleToggleSolo}
        >
          SOLO
        </button>
      </div>

      <div className="strip-meter-fader-row">
        <VuMeterCanvas channelIndex={index} height={190} />
        <VerticalFader
          value={channel.fader}
          onChange={handleFaderChange}
          lockKey={`ch:${channel.index}:fader`}
          label={`CH ${channel.index} Fader`}
          height={190}
        />
      </div>

      <div className="strip-footer">
        <span className="strip-ch-num">{`CH ${channel.index}`}</span>
        <div
          className="strip-scribble"
          data-testid={`channel-scribble-${channel.index}`}
          style={{
            backgroundColor: color.bg,
            color: color.fg,
            borderColor: color.accent,
          }}
          title={displayName}
        >
          {displayName}
        </div>
      </div>
    </div>
  );
});
