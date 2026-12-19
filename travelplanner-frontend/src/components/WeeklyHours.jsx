const days = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

function clock(minutes) {
  return [Math.floor(minutes / 60), minutes % 60].map(n => String(n).padStart(2, '0')).join(':');
}

function nextInterval(times) {
  if (!times.length) return { startMinute: 540, endMinute: 1020 };

  let end = 0;
  let gap = null;
  for (const { startMinute, endMinute } of [...times].sort((a, b) => a.startMinute - b.startMinute)) {
    if (startMinute == null || endMinute == null || startMinute >= endMinute || startMinute < end) return null;
    if (startMinute > end) gap = { startMinute: Math.max(end, startMinute - 60), endMinute: startMinute };
    end = endMinute;
  }
  return end < 1440 ? { startMinute: end, endMinute: Math.min(end + 60, 1440) } : gap;
}

export default function WeeklyHours({ periods, onChange, onUseDaily, defaultOpen = false }) {
  function change(period, field, value) {
    const [hour, minute] = value.split(':').map(Number);
    const minutes = value ? hour * 60 + minute : null;
    const updated = { ...period, [field]: field === 'endMinute' && minutes === 0 ? 1440 : minutes };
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
                           value={period[field] == null ? '' : clock(period[field] % 1440)}
                           onChange={event => change(period, field, event.target.value)} />
                  ))}
                  <button type="button" className="btn-secondary" aria-label={'Remove ' + days[day] + ' interval ' + (i + 1)}
                          onClick={() => onChange(periods.filter(p => p !== period))}>Remove</button>
                </div>
              ) : <div key={i}>{period.startMinute === 0 && period.endMinute === 1440 ? 'Open 24 hours' : `${clock(period.startMinute)} – ${clock(period.endMinute)}`}</div>)}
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
