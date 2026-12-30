import { describe, expect, it } from 'vitest';
import { formatCostaRicaDateTime } from '@/shared/utils/dateFormat';

describe('formatCostaRicaDateTime', () => {
  it('converts a UTC ISO timestamp to America/Costa_Rica (UTC-6)', () => {
    // 2026-06-15T20:30:00Z -> 15/06/2026 14:30 in America/Costa_Rica
    const formatted = formatCostaRicaDateTime('2026-06-15T20:30:00Z');

    expect(formatted).toContain('15/06/2026');
    expect(formatted).toContain('14:30');
  });

  it('throws on invalid date input', () => {
    expect(() => formatCostaRicaDateTime('not-a-date')).toThrow('Invalid UTC date value.');
  });
});
