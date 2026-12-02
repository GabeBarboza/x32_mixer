import { useMemo } from 'react';
import { CHANNEL_COUNT } from '../../meters/MeterBufferStore';
import { useMixerStore } from '../../store/mixerStore';
import { ChannelStrip } from './ChannelStrip';
import { MasterStrip } from './MasterStrip';

export function MixerBoard() {
  const bank = useMixerStore((s) => s.bank);

  const visibleIndices = useMemo(() => {
    if (bank === '1-16') {
      return Array.from({ length: 16 }, (_, i) => i);
    }
    if (bank === '17-32') {
      return Array.from({ length: 16 }, (_, i) => i + 16);
    }
    return Array.from({ length: CHANNEL_COUNT }, (_, i) => i);
  }, [bank]);

  return (
    <main className="console-body">
      <div className="channels-scroll" data-testid="channels-scroll">
        {visibleIndices.map((idx) => (
          <ChannelStrip key={idx} index={idx} />
        ))}
      </div>
      <MasterStrip />
    </main>
  );
}
