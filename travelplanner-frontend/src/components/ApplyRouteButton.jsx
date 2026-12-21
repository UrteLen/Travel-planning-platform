import { useEffect, useRef, useState } from 'react';
import { API_BASE } from '../apiConfig';
import { readError } from '../apiError';
import { remainingVisits } from '../routeSchedule';
import ConfirmDialog from './ConfirmDialog';

export default function ApplyRouteButton({ tripId, visits, schedule, disabled, onApplied }) {
  const [confirmation, setConfirmation] = useState(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const request = useRef(null);
  useEffect(() => () => request.current?.abort(), []);

  if (visits.some(v => !v.activityId)) {
    return <p className="text-muted">Generate a new route to add these activities to your calendar.</p>;
  }
  const count = remainingVisits(visits, schedule);

  async function apply() {
    setConfirmation(null);
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError('');
    try {
      const res = await fetch(`${API_BASE}/trips/${tripId}/scheduled-activities/apply-route/${visits[0].id}`, {
        method: 'POST', signal: controller.signal
      });
      if (!res.ok) throw new Error(await readError(res));
      if (!controller.signal.aborted) onApplied();
    } catch (err) {
      if (!controller.signal.aborted) setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  return (
    <>
      {confirmation && (
        <ConfirmDialog title="Apply route to calendar?" confirmLabel="Apply to Calendar"
                       fromPointer={confirmation.fromPointer} onCancel={() => setConfirmation(null)} onConfirm={apply}>
          Add {count} {count === 1 ? 'activity' : 'activities'} from the full suggested route to your calendar? Your existing scheduled activities will be kept.
        </ConfirmDialog>
      )}
      <button type="button" className="btn-primary" disabled={disabled || busy || !schedule || !count}
              onClick={event => setConfirmation({ fromPointer: event.detail > 0 })}>
        {busy ? 'Applying...' : count ? 'Apply to Calendar' : 'Added to Calendar'}
      </button>
      {error && <div role="alert" className="error-banner">{error}</div>}
    </>
  );
}
