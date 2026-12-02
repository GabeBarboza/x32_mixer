import { describe, expect, it, vi, beforeEach } from 'vitest';
import { act, fireEvent, render, screen } from '@testing-library/react';
import { ChannelStrip } from '../ChannelStrip';
import { mixerClient } from '../../../realtime/mixerClient';
import { useMixerStore } from '../../../store/mixerStore';

describe('EditableChannelName (H-009)', () => {
  beforeEach(() => {
    vi.restoreAllMocks();
    useMixerStore.setState({
      channels: Array.from({ length: 32 }, (_, i) => ({
        index: i + 1,
        name: '',
        color: (i % 7) + 1,
        fader: 0.75,
        faderDb: 0,
        pan: 0.5,
        muted: false,
        solo: false,
      })),
    });
  });

  it('CA-1: renames channel 3 from fallback CH 3 to "Voz Lead" on Enter', () => {
    const spy = vi.spyOn(mixerClient, 'setChannelName');
    render(<ChannelStrip index={2} />);

    const scribble = screen.getByTestId('channel-scribble-3');
    expect(scribble).toHaveTextContent('CH 3');

    fireEvent.click(scribble);
    const input = screen.getByTestId('channel-name-input-3') as HTMLInputElement;
    fireEvent.change(input, { target: { value: 'Voz Lead' } });
    fireEvent.keyDown(input, { key: 'Enter' });

    expect(spy).toHaveBeenCalledTimes(1);
    expect(spy).toHaveBeenCalledWith(2, 'Voz Lead');
    expect(screen.getByTestId('channel-scribble-3')).toHaveTextContent('Voz Lead');
  });

  it('CA-2: filters non-ASCII characters and truncates to 12 chars ("Bateria Acústica 99" -> "Bateria Acst")', () => {
    const spy = vi.spyOn(mixerClient, 'setChannelName');
    render(<ChannelStrip index={2} />);

    fireEvent.click(screen.getByTestId('channel-scribble-3'));
    const input = screen.getByTestId('channel-name-input-3') as HTMLInputElement;
    fireEvent.change(input, { target: { value: 'Bateria Acústica 99' } });
    fireEvent.keyDown(input, { key: 'Enter' });

    expect(spy).toHaveBeenCalledWith(2, 'Bateria Acst');
    expect(screen.getByTestId('channel-scribble-3')).toHaveTextContent('Bateria Acst');
  });

  it('CA-3: clearing text or entering only spaces sends "" and restores fallback CH 3 on blur/Enter', () => {
    useMixerStore.getState().setChannelNameLocal(2, 'Voz Lead');
    const spy = vi.spyOn(mixerClient, 'setChannelName');
    render(<ChannelStrip index={2} />);

    expect(screen.getByTestId('channel-scribble-3')).toHaveTextContent('Voz Lead');

    fireEvent.click(screen.getByTestId('channel-scribble-3'));
    const input = screen.getByTestId('channel-name-input-3') as HTMLInputElement;
    fireEvent.change(input, { target: { value: '   ' } });
    fireEvent.blur(input);

    expect(spy).toHaveBeenCalledWith(2, '');
    expect(screen.getByTestId('channel-scribble-3')).toHaveTextContent('CH 3');
  });

  it('CA-4: pressing Escape cancels editing without calling setChannelName and preserves original name', () => {
    useMixerStore.getState().setChannelNameLocal(2, 'Voz Lead');
    const spy = vi.spyOn(mixerClient, 'setChannelName');
    render(<ChannelStrip index={2} />);

    fireEvent.click(screen.getByTestId('channel-scribble-3'));
    const input = screen.getByTestId('channel-name-input-3') as HTMLInputElement;
    fireEvent.change(input, { target: { value: 'Outro' } });
    fireEvent.keyDown(input, { key: 'Escape' });

    expect(spy).not.toHaveBeenCalled();
    expect(screen.queryByTestId('channel-name-input-3')).not.toBeInTheDocument();
    expect(screen.getByTestId('channel-scribble-3')).toHaveTextContent('Voz Lead');
  });

  it('CA-5: updates channel 4 scribble strip when ChannelUpdated arrives from another client', () => {
    render(<ChannelStrip index={3} />);
    expect(screen.getByTestId('channel-scribble-4')).toHaveTextContent('CH 4');

    act(() => {
      useMixerStore.getState().applyChannelUpdate({
        index: 4,
        name: 'Teclado',
        color: 4,
        fader: 0.75,
        faderDb: 0,
        pan: 0.5,
        muted: false,
        solo: false,
      });
    });

    expect(screen.getByTestId('channel-scribble-4')).toHaveTextContent('Teclado');
  });
});
