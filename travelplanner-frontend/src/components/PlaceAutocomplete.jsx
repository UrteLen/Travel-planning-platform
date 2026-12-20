import { useEffect, useRef, useState } from 'react';
import { readError } from '../apiError';

async function getJson(url, signal) {
  const res = await fetch(url, { signal });
  if (!res.ok) throw new Error(await readError(res));
  return res.json();
}

export default function PlaceAutocomplete({ apiBase, citiesOnly = false, includeHours = false, label, value, onValueChange, onSelect, placeholder, required }) {
  const [typing, setTyping] = useState(false);
  const [suggestionState, setSuggestionState] = useState({ query: '', items: [] });
  const [sessionToken, setSessionToken] = useState(() => crypto.randomUUID());
  const [error, setError] = useState('');

  const [resolving, setResolving] = useState(false);
  const placeRequest = useRef(null);
  useEffect(() => () => placeRequest.current?.abort(), []);

  const resource = citiesOnly ? 'cities' : 'places';
  const query = value.trim();

  useEffect(() => {
    if (!typing || query.length < 2) return undefined;
    const controller = new AbortController();
    const timer = setTimeout(() => {
      const params = new URLSearchParams({ text: query, sessionToken });
      getJson(`${apiBase}/recommendations/${resource}?${params}`, controller.signal)
        .then(items => { if (!controller.signal.aborted) setSuggestionState({ query, items }); })
        .catch(err => { if (!controller.signal.aborted) setError(err.message); });
    }, 300);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
  }, [apiBase, resource, typing, query, sessionToken]);

  function handleChange(text) {
    setSuggestionState({ query: '', items: [] });
    setTyping(true);
    setError('');
    onValueChange(text);
  }

  async function choose(suggestion) {
    setTyping(false);
    placeRequest.current?.abort();
    const controller = new AbortController();
    placeRequest.current = controller;
    setResolving(true);
    try {
      const params = new URLSearchParams({ sessionToken });
      if (includeHours) params.set('includeHours', 'true');
      const location = await getJson(
        `${apiBase}/recommendations/${resource}/${encodeURIComponent(suggestion.placeId)}?${params}`, controller.signal);
      if (controller.signal.aborted) return;
      if (!Number.isFinite(location.latitude) || Math.abs(location.latitude) > 90 ||
          !Number.isFinite(location.longitude) || Math.abs(location.longitude) > 180) {
        throw new Error('Location unavailable. Choose another suggestion.');
      }
      setError('');
      onSelect({ ...location, name: suggestion.description });
    } catch (err) {
      if (!controller.signal.aborted) setError(err.message);
    } finally {
      if (!controller.signal.aborted) {
        placeRequest.current = null;
        setResolving(false);
        setSessionToken(crypto.randomUUID());
      }
    }
  }

  const suggestions = typing && suggestionState.query === query ? suggestionState.items : [];

  return (
    <div className="menu-wrap">
      <label className="form-field">{label}
        <input
          value={value}
          readOnly={resolving}
          onChange={e => handleChange(e.target.value)}
          onKeyDown={e => { if (e.key === 'Escape') setTyping(false); }}
          placeholder={placeholder}
          autoComplete="off"
          required={required}
        />
      </label>
      {!citiesOnly && typing && query && !error && <small>Select a location from the suggestions.</small>}
      {resolving && <p role="status">Getting location…</p>}
      {typing && query.length >= 2 && suggestionState.query === query && !suggestions.length && !error && (
        <p role="status">No matches found. Try a different name or address.</p>
      )}
      {error && <p className="panel-error">{error}</p>}
      {suggestions.length > 0 && (
        <div className="menu-panel" role="menu" style={{ right: 0 }}>
          {suggestions.map(suggestion => (
            <button
              key={suggestion.placeId}
              type="button"
              role="menuitem"
              className="menu-item"
              onClick={() => choose(suggestion)}
            >
              {suggestion.description}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}