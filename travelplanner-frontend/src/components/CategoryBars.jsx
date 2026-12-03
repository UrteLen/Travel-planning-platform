const eur = value => `€${Number(value || 0).toFixed(2)}`;

export default function CategoryBars({ results }) {
  if (!results || results.length === 0) return null;

  return (
    <div className="bars">
      {results.map(r => {
        const ratio = r.limit > 0 ? r.actualSpent / r.limit : (r.actualSpent > 0 ? 1 : 0);
        const reported = String(r.status || '').toLowerCase();
        const status = reported === 'exceeded' || reported === 'warning'
          ? reported
          : (ratio > 1 ? 'exceeded' : (ratio >= 0.8 ? 'warning' : 'ok'));
        const percent = Math.max(0, Math.min(100, Math.round(ratio * 100)));
        return (
          <div key={r.category}>
            <div className="bar-head">
              <span>{r.category}</span>
              <span>
                <span className={`badge ${status}`}>{status === 'ok' ? 'On track' : status === 'warning' ? 'Almost there' : 'Over limit'}</span>{' '}
                <span className={`bar-amount ${status}`}>{eur(r.actualSpent)} / {eur(r.limit)}</span>
              </span>
            </div>
            <div className="bar-track" role="img" aria-label={`${r.category}: ${percent}% of the limit used`}>
              <div className={`bar-fill ${status}`} style={{ width: `${percent}%` }} />
            </div>
          </div>
        );
      })}
    </div>
  );
}