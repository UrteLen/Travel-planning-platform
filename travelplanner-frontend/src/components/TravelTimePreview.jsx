import { useEffect, useState } from 'react';

const API_BASE = import.meta.env.VITE_API_URL
  ? `${import.meta.env.VITE_API_URL.replace(/\/$/, '')}/api`
  : 'https://localhost:7157/api';

export default function TravelTimePreview({ tripId, activityId, startTime, travelMode, scheduledActivityId }) {
  const [result, setResult] = useState(null);
  const key = JSON.stringify([tripId, activityId, startTime, travelMode, scheduledActivityId]);
  const shown = result?.key === key ? result : null;

  useEffect(() => {
    if (!tripId || !activityId || !startTime || !travelMode) return undefined;

    const controller = new AbortController();

    async function loadPreview() {
      try {
        const response = await fetch(`${API_BASE}/trips/${tripId}/scheduled-activities/travel-time-preview`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ activityId, startTime, travelMode, scheduledActivityId: scheduledActivityId ?? null }),
          signal: controller.signal
        });

        if (response.status === 409) {
          const error = await response.text();
          if (!controller.signal.aborted) setResult({ key, error });
          return;
        }
        if (!response.ok) throw new Error('Travel time is currently unavailable.');

        const { legs } = await response.json();
        if (!controller.signal.aborted) setResult({ key, legs });
      } catch {
        if (!controller.signal.aborted) setResult({ key, error: 'Travel time is currently unavailable.' });
      }
    }

    const timer = setTimeout(loadPreview, 400);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [tripId, activityId, startTime, travelMode, scheduledActivityId, key]);

  if (shown?.error) return <p className="text-muted" role="status">{shown.error}</p>;
  if (!shown?.legs?.length) return null;

  return (
    <div className="text-muted" aria-live="polite">
      {shown.legs.map((leg, index) => (
        <p key={index}>{leg.from} → {leg.to}: approximately {Math.ceil(leg.durationMinutes)} min</p>
      ))}
    </div>
  );
}
