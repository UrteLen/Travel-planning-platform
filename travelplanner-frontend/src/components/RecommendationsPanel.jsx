import { useEffect, useState } from 'react';
import { readError } from '../apiError';
import PlaceAutocomplete from './PlaceAutocomplete';
import usePlaceSelection from './usePlaceSelection';
import './RecommendationsPanel.css';

const PAGE_SIZE = 5;

const CATEGORIES = [
  { id: 'Food', label: 'Food' },
  { id: 'Accommodation', label: 'Accommodation' },
  { id: 'Activities', label: 'Activities' }
];

const RATING_OPTIONS = [
  { value: '', label: 'Any rating' },
  { value: '3.5', label: '3.5 and up' },
  { value: '4', label: '4.0 and up' },
  { value: '4.5', label: '4.5 and up' }
];

const SORT_OPTIONS = [
  { value: 'reviews', label: 'Most reviewed' },
  { value: 'rating', label: 'Top rated' }
];

function sortPlaces(places, sort) {
  if (sort === 'reviews') {
    return [...places].sort((a, b) => (b.ratingCount ?? 0) - (a.ratingCount ?? 0) || (b.rating ?? 0) - (a.rating ?? 0));
  }
  return places;
}

function startingCity(trip) {
  if (trip.destinationLatitude == null || trip.destinationLongitude == null) return null;
  return { name: trip.destination, latitude: trip.destinationLatitude, longitude: trip.destinationLongitude };
}

export default function RecommendationsPanel({ apiBase, trip, onAddActivity }) {
  const [query, setQuery] = useState(trip.destination || '');
  const [city, setCity] = useState(() => startingCity(trip));
  const [category, setCategory] = useState('Food');
  const [minRating, setMinRating] = useState('');
  const [sort, setSort] = useState('reviews');
  const [loaded, setLoaded] = useState({});
  const [failure, setFailure] = useState({ key: null, message: '' });
  const [shown, setShown] = useState({ key: null, count: PAGE_SIZE });

  const { choose, resolving, error } = usePlaceSelection({
    apiBase, resource: 'places', includeHours: true,
    onSelect: (location, place) => onAddActivity({ ...place, latitude: location.latitude, longitude: location.longitude,
      weeklyHours: location.weeklyHours, category })
  });

  const loadKey = city ? `${city.latitude}|${city.longitude}|${category}` : null;
  const entry = loadKey ? loaded[loadKey] : undefined;
  const hasEntry = entry !== undefined;

  useEffect(() => {
    if (!city || !loadKey || hasEntry) return undefined;
    let cancelled = false;
    const params = new URLSearchParams({
      latitude: String(city.latitude),
      longitude: String(city.longitude),
      category
    });

    fetch(`${apiBase}/recommendations?${params}`)
      .then(async res => {
        if (!res.ok) throw new Error(await readError(res));
        return res.json();
      })
      .then(places => { if (!cancelled) setLoaded(previous => ({ ...previous, [loadKey]: places })); })
      .catch(err => { if (!cancelled) setFailure({ key: loadKey, message: err.message }); });
    return () => { cancelled = true; };
  }, [apiBase, city, category, loadKey, hasEntry]);

  const minRatingValue = minRating ? Number(minRating) : 0;
  const places = hasEntry
  ? sortPlaces(
      entry.filter(place => !minRating || (place.rating != null && place.rating >= minRatingValue)),
      sort)
  : [];
  const failed = loadKey !== null && !hasEntry && failure.key === loadKey;
  const loading = loadKey !== null && !hasEntry && !failed;
  const viewKey = `${loadKey}|${minRating}|${sort}`;
  const visibleCount = shown.key === viewKey ? shown.count : PAGE_SIZE;
  const visiblePlaces = places.slice(0, visibleCount);

  function chooseCity(chosen) {
    setQuery(chosen.name);
    setCity(chosen);
  }

  return (
    <div>
      <h2>Recommendations</h2>
      {error && <p className="panel-error" role="alert">{error}</p>}
      {failed && <p className="panel-error">{failure.message}</p>}

      <div className="rec-filters">
        <PlaceAutocomplete citiesOnly
          apiBase={apiBase}
          label="City"
          value={query}
          onValueChange={setQuery}
          onSelect={chooseCity}
          placeholder="Start typing a city..."
        />
        <label className="form-field">Minimum rating
          <select value={minRating} onChange={e => setMinRating(e.target.value)}>
            {RATING_OPTIONS.map(option => (
              <option key={option.value} value={option.value}>{option.label}</option>
            ))}
          </select>
        </label>
        <label className="form-field">Sort by
          <select value={sort} onChange={e => setSort(e.target.value)}>
            {SORT_OPTIONS.map(option => (
              <option key={option.value} value={option.value}>{option.label}</option>
            ))}
          </select>
        </label>
      </div>

      <div className="rec-categories" role="group" aria-label="Category">
        {CATEGORIES.map(item => (
          <button
            key={item.id}
            type="button"
            className={`rec-chip ${item.id === category ? 'active' : ''}`}
            aria-pressed={item.id === category}
            onClick={() => setCategory(item.id)}
          >
            {item.label}
          </button>
        ))}
      </div>

      {!city && <p className="text-muted rec-status">Choose a city from the suggestions to see recommended places.</p>}
      {city && <p className="text-muted rec-status">Showing places near {city.name}.</p>}
      {loading && <p className="text-muted">Loading recommendations...</p>}

      {hasEntry && places.length === 0 && (
        <p className="text-muted">No places found. Try a lower minimum rating.</p>
      )}

      {places.length > 0 && (
        <>
          <p className="text-muted rec-status">
            Showing {visiblePlaces.length} of {places.length} places
          </p>
          <ul className="list">
            {visiblePlaces.map(place => (
              <li key={place.placeId} className="list-item rec-place">
                <div className="rec-place-info">
                  <strong>{place.name}</strong>
                  <div className="text-muted">{place.address}</div>
                  <div className="rec-place-rating">
                    {place.rating != null
                      ? `★ ${place.rating.toFixed(1)} (${place.ratingCount ?? 0} reviews)`
                      : 'No rating yet'}
                  </div>
                </div>
                <button
                  type="button"
                  className="btn-outline"
                  disabled={Boolean(resolving)}
                  aria-label={`Add activity: ${place.name}`}
                  onClick={() => choose(place)}
                >
                  {resolving === place.placeId ? 'Loading…' : 'Add activity'}
                </button>
                <a
                  className="btn-secondary"
                  href={`https://www.google.com/maps/search/?api=1&query=Google&query_place_id=${encodeURIComponent(place.placeId)}`}
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  Open in Google Maps
                </a>
              </li>
            ))}
          </ul>
          <div className="rec-more">
            {visibleCount < places.length && (
              <button
                type="button"
                className="btn-outline"
                onClick={() => setShown({ key: viewKey, count: visibleCount + PAGE_SIZE })}
              >
                Show more
              </button>
            )}
            {visibleCount > PAGE_SIZE && (
              <button
                type="button"
                className="btn-secondary"
                onClick={() => setShown({ key: viewKey, count: PAGE_SIZE })}
              >
                Show less
              </button>
            )}
          </div>
        </>
      )}

      <p className="text-muted rec-source">Place data from Google Maps.</p>
    </div>
  );
}