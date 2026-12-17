export const tracker = 'TRK-001';
export const fixedNow = '2026-01-15T10:30:00Z';
export const defaultBounds = { from: '2026-01-14T10:30:00.000Z', to: '2026-01-15T10:30:00.000Z' };
export const first = { latitude: 52.223217, longitude: 21.012675, recordedAt: '2026-01-15T09:00:00.1234566Z' };
export const middle = { latitude: 52.230891, longitude: 21.021621, recordedAt: '2026-01-15T10:10:00Z' };
export const latest = { latitude: 52.240193, longitude: 21.032897, recordedAt: '2026-01-15T10:28:00.1234567Z' };
export const conflict = { ...latest, latitude: 52.249999 };
export const positions = [first, middle, latest];
export const coordinateSentinels = [...positions, conflict, { latitude: 52.471928, longitude: 20.549271 }]
  .flatMap(point => [String(point.latitude), String(point.longitude)]);
export const positionsPath = (id: string) => `/api/trackers/${id}/positions`;
export const mapPath = (id = tracker) => `/trackers/${id}/map`;
