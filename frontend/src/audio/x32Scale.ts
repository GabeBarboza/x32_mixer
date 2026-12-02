export const FADER_STEPS = 1024;
export const FADER_NOMINAL = 0.75;
export const PAN_CENTER = 0.5;

export function clamp01(value: number): number {
  if (!Number.isFinite(value)) return 0;
  return Math.min(1, Math.max(0, value));
}

export function quantizeFader(value: number): number {
  const clamped = clamp01(value);
  return Math.round(clamped * (FADER_STEPS - 1)) / (FADER_STEPS - 1);
}

/**
 * Converts a normalized X32 fader value [0.0, 1.0] to dB.
 * Returns -Infinity for 0.0.
 */
export function faderToDb(value: number): number {
  const f = clamp01(value);
  if (f <= 0) return -Infinity;
  if (f <= 0.0625) return f * 480 - 90;
  if (f <= 0.25) return f * 160 - 70;
  if (f <= 0.5) return f * 80 - 50;
  return f * 40 - 30;
}

/**
 * Converts a dB value (-Infinity or [-90, +10]) to normalized X32 fader [0.0, 1.0].
 */
export function dbToFader(db: number): number {
  if (!Number.isFinite(db) || db <= -90) return 0;
  if (db >= 10) return 1;
  if (db <= -60) return (db + 90) / 480;
  if (db <= -30) return (db + 70) / 160;
  if (db <= -10) return (db + 50) / 80;
  return (db + 30) / 40;
}

/**
 * Formats a normalized fader value [0.0, 1.0] as dB display string:
 * "-∞", "+10.0 dB", "0.0 dB", "-4.7 dB".
 */
export function faderToDbString(value: number): string {
  const db = faderToDb(value);
  if (!Number.isFinite(db)) return '-∞';
  const rounded = Math.abs(db) < 0.05 ? 0 : db;
  const sign = rounded > 0 ? '+' : '';
  return `${sign}${rounded.toFixed(1)} dB`;
}

/**
 * Converts normalized PAN [0.0, 1.0] to integer [-100, +100] in steps of 2.
 */
export function panToSignedInt(value: number): number {
  const p = clamp01(value);
  const raw = (p - 0.5) * 200;
  return Math.round(raw / 2) * 2;
}

/**
 * Formats normalized PAN [0.0, 1.0] as "100L", "C", "100R".
 */
export function panToLabel(value: number): string {
  const signed = panToSignedInt(value);
  if (signed === 0) return 'C';
  if (signed < 0) return `${Math.abs(signed)}L`;
  return `${signed}R`;
}

/**
 * Sanitizes a channel or bus name to printable ASCII (0x20..0x7E), max 12 chars.
 * Falls back to `CH <N>` or `MASTER` when empty.
 */
export function sanitizeChannelName(name: string | null | undefined, fallback: string): string {
  if (!name) return fallback;
  let cleaned = '';
  for (let i = 0; i < name.length && cleaned.length < 12; i++) {
    const code = name.charCodeAt(i);
    if (code >= 0x20 && code <= 0x7e) {
      cleaned += name[i];
    }
  }
  const trimmed = cleaned.trim();
  return trimmed.length > 0 ? trimmed : fallback;
}
