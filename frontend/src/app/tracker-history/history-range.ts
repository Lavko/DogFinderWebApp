const minute = 60_000;
const day = 24 * 60 * minute;
const presetDuration = {
  '5m': 5 * minute,
  '15m': 15 * minute,
  '1h': 60 * minute,
  '4h': 4 * 60 * minute,
  '24h': day,
  '7d': 7 * day,
} as const;

export type HistoryRange = keyof typeof presetDuration | {
  readonly from: Date;
  readonly to: Date;
};

export interface UtcBounds {
  readonly from: string;
  readonly to: string;
}

export function resolveBounds(range: HistoryRange): UtcBounds | null {
  let from: number;
  let to: number;
  if (typeof range === 'string') {
    to = Date.now();
    from = to - presetDuration[range];
  } else {
    from = range.from.getTime();
    to = range.to.getTime();
  }

  if (!Number.isFinite(from) || !Number.isFinite(to) || to <= from || to - from > presetDuration['7d']) {
    return null;
  }

  const fromUtc = new Date(from).toISOString();
  const toUtc = new Date(to).toISOString();
  // The contract and SQL Server use four-digit years starting at 0001.
  return [fromUtc, toUtc].every(value => value.length === 24 && !value.startsWith('0000'))
    ? { from: fromUtc, to: toUtc }
    : null;
}
