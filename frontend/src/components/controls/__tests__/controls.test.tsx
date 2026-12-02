import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { ParameterEchoLock } from '../../../controls/ParameterEchoLock';
import { PanSlider } from '../PanSlider';
import { VerticalFader } from '../VerticalFader';

describe('VerticalFader & PanSlider (CA-4)', () => {
  it('resets VerticalFader to 0.75 (0.0 dB) on double click', () => {
    const onChange = vi.fn();
    render(<VerticalFader value={0.25} onChange={onChange} lockKey="ch:1:fader" label="CH 1 Fader" />);

    const slider = screen.getByRole('slider', { name: 'CH 1 Fader' });
    fireEvent.doubleClick(slider);

    expect(onChange).toHaveBeenCalledWith(0.75);
  });

  it('resets PanSlider to 0.5 (C) on double click', () => {
    const onChange = vi.fn();
    render(<PanSlider value={0.1} onChange={onChange} lockKey="ch:1:pan" label="CH 1 PAN" />);

    const slider = screen.getByRole('slider', { name: 'CH 1 PAN' });
    fireEvent.doubleClick(slider);

    expect(onChange).toHaveBeenCalledWith(0.5);
  });

  it('activates and releases ParameterEchoLock during pointer drag', () => {
    const echoLock = new ParameterEchoLock(150);
    const onChange = vi.fn();
    render(
      <VerticalFader
        value={0.5}
        onChange={onChange}
        lockKey="ch:2:fader"
        echoLock={echoLock}
        label="CH 2 Fader"
      />,
    );

    const slider = screen.getByRole('slider', { name: 'CH 2 Fader' });
    slider.setPointerCapture = vi.fn();
    slider.getBoundingClientRect = () =>
      ({ top: 0, bottom: 180, height: 180, left: 0, right: 34, width: 34 }) as DOMRect;

    fireEvent.pointerDown(slider, { pointerId: 1, button: 0, pointerType: 'mouse', clientY: 90 });
    expect(echoLock.isLocked('ch:2:fader')).toBe(true);

    fireEvent.pointerUp(slider, { pointerId: 1, clientY: 45 });
    // Still in 150ms grace window immediately after release
    expect(echoLock.isLocked('ch:2:fader', Date.now())).toBe(true);
    // Released after grace window
    expect(echoLock.isLocked('ch:2:fader', Date.now() + 200)).toBe(false);
  });
});
