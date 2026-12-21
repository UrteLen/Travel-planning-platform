import { useEffect, useRef, useState } from 'react';
import { readError } from '../apiError';

export async function getJson(url, signal) {
  const res = await fetch(url, { signal });
  if (!res.ok) throw new Error(await readError(res));
  return res.json();
}

function hasCoordinates(place) {
  return Number.isFinite(place.latitude) && Math.abs(place.latitude) <= 90 &&
    Number.isFinite(place.longitude) && Math.abs(place.longitude) <= 180;
}

export default function usePlaceSelection({ apiBase, resource, includeHours, sessionToken, resetSession, onSelect }) {
  const [error, setError] = useState('');
  const [resolving, setResolving] = useState(false);
  const placeRequest = useRef(null);
  useEffect(() => () => placeRequest.current?.abort(), []);

  async function choose(suggestion) {
    setError('');
    placeRequest.current?.abort();
    const controller = new AbortController();
    placeRequest.current = controller;
    setResolving(suggestion.placeId);
    try {
      const params = new URLSearchParams();
      if (sessionToken) params.set('sessionToken', sessionToken);
      if (includeHours) params.set('includeHours', 'true');
      const location = await getJson(
        `${apiBase}/recommendations/${resource}/${encodeURIComponent(suggestion.placeId)}?${params}`, controller.signal);
      if (controller.signal.aborted) return;
      if (!hasCoordinates(location)) {
        throw new Error('Location unavailable. Choose another suggestion.');
      }
      onSelect(location, suggestion);
    } catch (err) {
      if (controller.signal.aborted) return;
      // Recommendations already have coordinates even when place details are unavailable.
      if (hasCoordinates(suggestion)) onSelect(suggestion, suggestion);
      else setError(err.message);
    } finally {
      if (!controller.signal.aborted) {
        placeRequest.current = null;
        setResolving(false);
        resetSession?.();
      }
    }
  }

  return { choose, resolving, error, setError };
}
