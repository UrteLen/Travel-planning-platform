import { useEffect, useState } from 'react';
import { API_BASE } from './apiConfig';
import { readError } from './apiError';

export default function useTripSchedule(tripId, tab, revision) {
  const [result, setResult] = useState(null);

  useEffect(() => {
    if (!tripId || !['overview', 'itinerary', 'calendar', 'summary'].includes(tab)) return;
    const controller = new AbortController();
    async function load() {
      const key = { tripId, tab, revision };
      try {
        const res = await fetch(`${API_BASE}/trips/${tripId}/scheduled-activities`, { signal: controller.signal });
        if (!res.ok) throw new Error(await readError(res));
        const entries = await res.json();
        entries.sort((a, b) => a.startTime.localeCompare(b.startTime));
        if (!controller.signal.aborted) setResult({ ...key, entries });
      } catch (err) {
        if (!controller.signal.aborted) setResult({ ...key, error: err.message });
      }
    }
    load();
    return () => controller.abort();
  }, [tripId, tab, revision]);

  return result && result.tripId === tripId && result.tab === tab && result.revision === revision ? result : {};
}
