import { useEffect, useRef, useState } from 'react';
import { ConnectionBanner } from './components/mixer/ConnectionBanner';
import { ConnectionModal } from './components/mixer/ConnectionModal';
import { MixerBoard } from './components/mixer/MixerBoard';
import { TopBar } from './components/mixer/TopBar';
import { mixerClient } from './realtime/mixerClient';
import { useMixerStore } from './store/mixerStore';

export function App() {
  const session = useMixerStore((s) => s.session);
  const [modalOpen, setModalOpen] = useState(false);
  const checkedInitialSession = useRef(false);

  useEffect(() => {
    let active = true;
    mixerClient.connect().catch(() => {
      // Connection state is reflected in the store
    });
    return () => {
      if (active) {
        active = false;
        void mixerClient.disconnect();
      }
    };
  }, []);

  useEffect(() => {
    if (session && !checkedInitialSession.current) {
      checkedInitialSession.current = true;
      if (session.status === 'Disconnected' || session.status === 0) {
        setModalOpen(true);
      }
    }
  }, [session]);

  return (
    <div className="console-shell">
      <TopBar onOpenConnectionModal={() => setModalOpen(true)} />
      <ConnectionBanner onOpenConnectionModal={() => setModalOpen(true)} />
      <MixerBoard />
      <ConnectionModal
        isOpen={modalOpen}
        onClose={() => setModalOpen(false)}
      />
    </div>
  );
}

export default App;
