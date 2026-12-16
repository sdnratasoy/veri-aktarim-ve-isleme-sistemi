import type { ImportStatus } from '../api/types';
import { STATUS_LABELS, isActive } from '../utils/format';

interface StatusBadgeProps {
  status: ImportStatus;
}

export function StatusBadge({ status }: StatusBadgeProps) {
  const pulsing = isActive(status);
  return (
    <span className={`status-badge status-badge--${status.toLowerCase()}`}>
      <span className={`status-badge__dot${pulsing ? ' is-pulsing' : ''}`} aria-hidden="true" />
      {STATUS_LABELS[status]}
    </span>
  );
}
