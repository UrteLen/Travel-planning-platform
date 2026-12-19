const MINUTES_PER_HOUR = 60;
const MINUTES_PER_DAY = 24 * MINUTES_PER_HOUR;
const days = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

function clock(minutes) {
  return [Math.floor(minutes / MINUTES_PER_HOUR), minutes % MINUTES_PER_HOUR].map(n => String(n).padStart(2, '0')).join(':');
}

function nextInterval(times) {
  if (!times.length) return { startMinute: 9 * MINUTES_PER_HOUR, endMinute: 17 * MINUTES_PER_HOUR };

  const sorted = [...times].sort((a, b) => a.startMinute - b.startMinute);
  let previousEnd = 0;
  let lastGap = null;
  for (const { startMinute, endMinute } of sorted) {
    if (startMinute == null || endMinute == null) return null;
    if (startMinute >= endMinute || startMinute < previousEnd) return null;

    if (startMinute > previousEnd) {
      lastGap = {
        startMinute: Math.max(previousEnd, startMinute - MINUTES_PER_HOUR),
        endMinute: startMinute
      };
    }
    previousEnd = endMinute;
  }

  // If the last interval ends at midnight, use the last available gap instead.
  if (previousEnd === MINUTES_PER_DAY) return lastGap;
  return {
    startMinute: previousEnd,
    endMinute: Math.min(previousEnd + MINUTES_PER_HOUR, MINUTES_PER_DAY)
  };
}

export default function WeeklyHours({ periods, onChange, onUseDaily, defaultOpen = false }) {
  function change(period, field, value) {
    const [hour, minute] = value.split(':').map(Number);
    const minutes = value ? hour * MINUTES_PER_HOUR + minute : null;
    const updated = { ...period, [field]: field === 'endMinute' && minutes === 0 ? MINUTES_PER_DAY : minutes };
    onChange(periods.map(p => p === period ? updated : p));
  }

  return (
    <details className="ap-advanced" open={defaultOpen || Boolean(onChange)}>
      <summary>Weekly opening hours</summary>
      {onChange && <p className="text-muted">
        Review local hours before saving. Holiday hours may differ. Use 00:00 for midnight and split overnight hours across two days.
      </p>}
      {[1, 2, 3, 4, 5, 6, 0].map(day => {
        const times = periods.filter(p => p.day === day);
        const next = onChange && nextInterval(times);
        return (
          <div className="ap-hours-day" key={day}>
            <strong>{days[day]}</strong>
            <div>
              {!times.length && 'Closed'}
              {times.map((period, i) => onChange ? (
                <div key={i} className="ap-hours-range">
                  {['startMinute', 'endMinute'].map(field => (
                    <input key={field} type="time" required
                           aria-label={days[day] + (field === 'startMinute' ? ' opens ' : ' closes ') + (i + 1)}
                           value={period[field] == null ? '' : clock(period[field] % MINUTES_PER_DAY)}
                           onChange={event => change(period, field, event.target.value)} />
                  ))}
                  <button type="button" className="btn-secondary" aria-label={'Remove ' + days[day] + ' interval ' + (i + 1)}
                          onClick={() => onChange(periods.filter(p => p !== period))}>Remove</button>
                </div>
              ) : <div key={i}>{period.startMinute === 0 && period.endMinute === MINUTES_PER_DAY ? 'Open 24 hours' : `${clock(period.startMinute)} – ${clock(period.endMinute)}`}</div>)}
            </div>
            {onChange && <button type="button" className="btn-secondary" aria-label={'Add ' + days[day] + ' interval'}
              disabled={!next} onClick={() => onChange([...periods, { day, ...next }])}>+ Add</button>}
          </div>
        );
      })}
      {onChange && !periods.length && <p role="status">Closed all week. Add an interval or switch to daily hours.</p>}
      {onUseDaily && <button type="button" className="btn-secondary ap-hours-switch" onClick={onUseDaily}>
        Use the same hours every day
      </button>}
    </details>
  );
}
