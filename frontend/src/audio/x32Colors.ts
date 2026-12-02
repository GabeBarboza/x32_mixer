export interface X32ColorSpec {
  readonly id: number;
  readonly code: string;
  readonly inverted: boolean;
  readonly bg: string;
  readonly fg: string;
  readonly accent: string;
}

export const X32_COLORS: readonly X32ColorSpec[] = [
  { id: 0, code: 'OFF', inverted: false, bg: '#1e2228', fg: '#9aa3af', accent: '#3b424d' },
  { id: 1, code: 'RD', inverted: false, bg: '#7f1d1d', fg: '#fecaca', accent: '#ef4444' },
  { id: 2, code: 'GN', inverted: false, bg: '#14532d', fg: '#bbf7d0', accent: '#22c55e' },
  { id: 3, code: 'YE', inverted: false, bg: '#713f12', fg: '#fef08a', accent: '#eab308' },
  { id: 4, code: 'BL', inverted: false, bg: '#1e3a8a', fg: '#bfdbfe', accent: '#3b82f6' },
  { id: 5, code: 'MG', inverted: false, bg: '#701a75', fg: '#f5d0fe', accent: '#d946ef' },
  { id: 6, code: 'CY', inverted: false, bg: '#164e63', fg: '#a5f3fc', accent: '#06b6d4' },
  { id: 7, code: 'WH', inverted: false, bg: '#374151', fg: '#f9fafb', accent: '#e5e7eb' },
  { id: 8, code: 'OFFi', inverted: true, bg: '#3b424d', fg: '#111827', accent: '#6b7280' },
  { id: 9, code: 'RDi', inverted: true, bg: '#ef4444', fg: '#111827', accent: '#fca5a5' },
  { id: 10, code: 'GNi', inverted: true, bg: '#22c55e', fg: '#052e16', accent: '#86efac' },
  { id: 11, code: 'YEi', inverted: true, bg: '#eab308', fg: '#1c1917', accent: '#fde047' },
  { id: 12, code: 'BLi', inverted: true, bg: '#3b82f6', fg: '#0f172a', accent: '#93c5fd' },
  { id: 13, code: 'MGi', inverted: true, bg: '#d946ef', fg: '#1e1b4b', accent: '#f0abfc' },
  { id: 14, code: 'CYi', inverted: true, bg: '#06b6d4', fg: '#083344', accent: '#67e8f9' },
  { id: 15, code: 'WHi', inverted: true, bg: '#f3f4f6', fg: '#111827', accent: '#ffffff' },
] as const;

export function getX32Color(colorId: number): X32ColorSpec {
  const idx = Math.trunc(colorId);
  if (idx >= 0 && idx < X32_COLORS.length) {
    return X32_COLORS[idx];
  }
  return X32_COLORS[0];
}
