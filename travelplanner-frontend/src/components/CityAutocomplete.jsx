import { useEffect, useState } from 'react';
import { readError } from '../apiError';

async function getJson(url) {
  const res = await fetch(url);
  if (!res.ok) throw new Error(await readError(res));
  return res.json();
}

// Text field that suggests cities while the user types.
// onValueChange(text) is called on every edit; onSelect({ name, latitude, longitude }) when a city is chosen.
export default function CityAutocomplete({ apiBase, label, value, onValueChange, onSelect, placeholder, required }) {
  const [typing, setTyping] = useState(false);
  const [suggestionState, setSuggestionState] = useState({ query: '', items: [] });
  const [sessionToken, setSessionToken] = useState(() => crypto.randomUUID());
  const [error, setError] = useState('');

  const query = value.trim();

  useEffect(() => {
    if (!typing || query.length < 2) return undefined;
    let cancelled = false;
    const timer = setTimeout(() => {
      const params = new URLSearchParams({ text: query, sessionToken });
      getJson(`${apiBase}/recommendations/cities?${params}`)
        .then(items => { if (!cancelled) setSuggestionState({ query, items }); })
        .catch(err => { if (!cancelled) setError(err.message); });
    }, 300);
    return () => {
      cancelled = true;
      clearTimeout(timer);
    };
  }, [apiBase, typing, query, sessionToken]);

  function handleChange(text) {
    setTyping(true);
    setError('');
    onValueChange(text);
  }

  async function choose(suggestion) {
    setTyping(false);
    try {
      const params = new URLSearchParams({ sessionToken });
      const location = await getJson(
        `${apiBase}/recommendations/cities/${encodeURIComponent(suggestion.placeId)}?${params}`);
      setError('');
      onSelect({ name: suggestion.description, latitude: location.latitude, longitude: location.longitude });
    } catch (err) {
      setError(err.message);
    } finally {
      setSessionToken(crypto.randomUUID());
    }
  }

  const suggestions = typing && suggestionState.query === query ? suggestionState.items : [];

  return (
    <div className="menu-wrap">
      <label className="form-field">{label}
        <input
          value={value}
          onChange={e => handleChange(e.target.value)}
          onKeyDown={e => { if (e.key === 'Escape') setTyping(false); }}
          placeholder={placeholder}
          autoComplete="off"
          required={required}
        />
      </label>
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