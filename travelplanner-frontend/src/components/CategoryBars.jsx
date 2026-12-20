import { budgetStatusLabel } from '../budgetStatus';
const eur = value => `€${Number(value || 0).toFixed(2)}`;

export default function CategoryBars({ results }) {
  if (!results || results.length === 0) return null;

  return (
    <div className="bars">
      {results.map(r => {
        const status = r.status?.toLowerCase() || 'ok';
        const ratio = r.limit > 0 ? r.actualSpent / r.limit : (r.actualSpent > 0 ? 1 : 0);
        const percent = Math.max(0, Math.min(100, Math.round(ratio * 100)));
        return (
          <div key={r.category}>
            <div className="bar-head">
              <span>{r.category}</span>
              <span>
                <span className={`badge ${status}`}>{budgetStatusLabel(r)}</span>{' '}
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
