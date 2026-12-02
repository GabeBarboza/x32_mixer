import { describe, expect, it } from 'vitest';
import { getX32Color, X32_COLORS } from '../x32Colors';
import { faderToDbString, panToLabel, sanitizeChannelName } from '../x32Scale';

describe('x32Scale (CA-1)', () => {
  it('converts X32 fader floats to exact dB strings', () => {
    expect(faderToDbString(0.0)).toBe('-∞');
    expect(faderToDbString(0.0625)).toBe('-60.0 dB');
    expect(faderToDbString(0.25)).toBe('-30.0 dB');
    expect(faderToDbString(0.5)).toBe('-10.0 dB');
    expect(faderToDbString(0.75)).toBe('0.0 dB');
    expect(faderToDbString(1.0)).toBe('+10.0 dB');
  });

  it('converts PAN float to 100L / C / 100R', () => {
    expect(panToLabel(0.0)).toBe('100L');
    expect(panToLabel(0.5)).toBe('C');
    expect(panToLabel(1.0)).toBe('100R');
  });

  it('sanitizes channel names to printable ASCII max 12 chars with fallback', () => {
    expect(sanitizeChannelName('Vocals\u0007LeadExtraLong', 'CH 1')).toBe('VocalsLeadEx');
    expect(sanitizeChannelName('   ', 'CH 2')).toBe('CH 2');
    expect(sanitizeChannelName(null, 'MASTER')).toBe('MASTER');
  });

  it('exposes 16-entry read-only X32 color palette', () => {
    expect(X32_COLORS).toHaveLength(16);
    expect(getX32Color(0).code).toBe('OFF');
    expect(getX32Color(1).code).toBe('RD');
    expect(getX32Color(15).code).toBe('WHi');
    expect(getX32Color(99).code).toBe('OFF');
  });
});
