import type { ImportStatus } from '../api/types';

export const STATUS_LABELS: Record<ImportStatus, string> = {
  Pending: 'Bekliyor',
  Processing: 'İşleniyor',
  Completed: 'Tamamlandı',
  PartiallyCompleted: 'Kısmen tamamlandı',
  Failed: 'Başarısız'
};

export const ERROR_TYPE_LABELS: Record<'Validation' | 'Duplicate', string> = {
  Validation: 'Doğrulama',
  Duplicate: 'Mükerrer'
};

const numberFormatter = new Intl.NumberFormat('tr-TR');
const dateTimeFormatter = new Intl.DateTimeFormat('tr-TR', {
  day: '2-digit',
  month: 'short',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit'
});

export function isActive(status: ImportStatus): boolean {
  return status === 'Pending' || status === 'Processing';
}

export function formatNumber(value: number): string {
  return numberFormatter.format(value);
}

export function formatBytes(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }

  const units = ['KB', 'MB', 'GB'];
  let value = bytes / 1024;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit += 1;
  }

  return `${value.toFixed(1).replace('.', ',')} ${units[unit]}`;
}

export function formatDateTime(iso: string | null): string {
  return iso ? dateTimeFormatter.format(new Date(iso)) : '—';
}

export function formatDuration(startIso: string | null, endIso: string | null): string {
  if (!startIso) {
    return '—';
  }

  const start = Date.parse(startIso);
  const end = endIso ? Date.parse(endIso) : Date.now();
  const totalSeconds = Math.max(0, Math.round((end - start) / 1000));

  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = totalSeconds % 60;

  if (hours > 0) {
    return `${hours} sa ${minutes} dk`;
  }
  if (minutes > 0) {
    return `${minutes} dk ${seconds} sn`;
  }
  return `${seconds} sn`;
}
