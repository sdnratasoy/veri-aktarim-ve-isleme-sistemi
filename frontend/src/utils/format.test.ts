import { describe, expect, it } from 'vitest';
import { formatBytes, formatDuration, formatNumber, isActive } from './format';

describe('formatNumber', () => {
  it('groups thousands with Turkish separators', () => {
    expect(formatNumber(1234567)).toBe('1.234.567');
  });
});

describe('formatBytes', () => {
  it('uses bytes for small values and Turkish decimal commas for larger ones', () => {
    expect(formatBytes(0)).toBe('0 B');
    expect(formatBytes(1536)).toBe('1,5 KB');
    expect(formatBytes(5 * 1024 * 1024)).toBe('5,0 MB');
  });
});

describe('formatDuration', () => {
  it('shows minutes and seconds for finished jobs', () => {
    expect(formatDuration('2026-01-01T10:00:00Z', '2026-01-01T10:02:05Z')).toBe('2 dk 5 sn');
  });

  it('returns a dash when the job has not started', () => {
    expect(formatDuration(null, null)).toBe('—');
  });
});

describe('isActive', () => {
  it('treats pending and processing jobs as active', () => {
    expect(isActive('Pending')).toBe(true);
    expect(isActive('Processing')).toBe(true);
    expect(isActive('Completed')).toBe(false);
    expect(isActive('Failed')).toBe(false);
  });
});
