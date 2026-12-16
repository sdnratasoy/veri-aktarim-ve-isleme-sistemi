interface ProgressBarProps {
  value: number;
  active?: boolean;
  label?: string;
}

export function ProgressBar({ value, active = false, label }: ProgressBarProps) {
  const clamped = Math.min(100, Math.max(0, value));

  return (
    <div
      className="progress"
      role="progressbar"
      aria-label={label ?? 'İlerleme'}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={Math.round(clamped)}
    >
      <div className={`progress__fill${active ? ' is-active' : ''}`} style={{ width: `${clamped}%` }} />
    </div>
  );
}
