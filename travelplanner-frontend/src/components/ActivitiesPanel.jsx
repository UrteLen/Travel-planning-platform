import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import ConfirmDialog from './ConfirmDialog';
import { API_BASE } from '../apiConfig';
import './ActivitiesPanel.css';
import WeeklyHours from './WeeklyHours';
import PlaceAutocomplete from './PlaceAutocomplete';
import HelpTip from './HelpTip';
import TravelModeSelect from './TravelModeSelect';
import TravelTimePreview from './TravelTimePreview';

const CATEGORIES = ['Activities', 'Food', 'Transport', 'Accommodation'];

async function api(path, options = {}) {
  const response = await fetch(`${API_BASE}${path}`, options);
  if (!response.ok) {
    const body = await response.text();
    let message = body || `Request failed (${response.status}).`;
    try {
      const parsed = JSON.parse(body);
      message = parsed.detail || parsed.title || parsed.error || message;
    } catch { /* The API sometimes returns plain text. */ }
    throw new Error(message);
  }
  if (response.status === 204) return null;
  const body = await response.text();
  return body ? JSON.parse(body) : null;
}

function formatMoney(value) {
  return new Intl.NumberFormat('en-IE', { style: 'currency', currency: 'EUR', maximumFractionDigits: 2 }).format(value || 0);
}

function durationInHours(value) {
  if (!value) return 0;
  const [hours, minutes, seconds] = value.split(':');
  const [days, hour] = hours.includes('.') ? hours.split('.') : [0, hours];
  return Number(days) * 24 + Number(hour) + Number(minutes) / 60 + Number(seconds ?? 0) / 3600;
}

function formatDuration(value) {
  const total = Math.round(durationInHours(value) * 60);
  const h = Math.floor(total / 60);
  const min = total % 60;
  return h && min ? `${h}h ${min}m` : h ? `${h}h` : `${min}m`;
}

function formatScheduleRange(startTime, endTime) {
  const start = new Date(startTime);
  const end = new Date(endTime);
  const dateOptions = { day: 'numeric', month: 'short', year: 'numeric' };
  const timeOptions = { hour: '2-digit', minute: '2-digit', hour12: false };
  const startText = start.toLocaleString('en-GB', { ...dateOptions, ...timeOptions });
  const endText = start.toDateString() === end.toDateString()
    ? end.toLocaleTimeString('en-GB', timeOptions)
    : end.toLocaleString('en-GB', { ...dateOptions, ...timeOptions });
  return `${startText} – ${endText}`;
}

function hoursForPlace(place) {
  return {
    weeklyHours: place?.weeklyHours ?? null,
    dailyHours: !place?.weeklyHours,
    editingHours: false,
    openingTime: '',
    closingTime: ''
  };
}

function savedLocation(activity) {
  return {
    location: '',
    place: activity.location,
    ...hoursForPlace(activity),
    openingTime: activity.openingTime?.replace(/:00$/, '') ?? '',
    closingTime: activity.closingTime?.replace(/:00$/, '') ?? ''
  };
}

function toTimeSpan(time) {
  return time.length === 5 ? `${time}:00` : time;
}

const initialForm = () => ({
  name: '', category: 'Activities', durationHours: '', estimatedCost: '',
  location: '', place: null, optional: true, ...hoursForPlace(null)
});

function initialScheduleTime(startDate, endDate) {
  const today = new Date();
  const yyyy = today.getFullYear();
  const mm = String(today.getMonth() + 1).padStart(2, '0');
  const dd = String(today.getDate()).padStart(2, '0');
  const currentDay = `${yyyy}-${mm}-${dd}`;
  const first = startDate?.slice(0, 10);
  const last = endDate?.slice(0, 10);
  const day = first && last && currentDay >= first && currentDay <= last ? currentDay : (first || currentDay);
  return `${day}T09:00`;
}

export default function ActivitiesPanel({
  tripId, participantId,
  tripStartDate, tripEndDate, recommendation,
  onScheduleChange, onOpenCalendar
}) {
  const [activities, setActivities] = useState([]);
  const [scheduledActivities, setScheduledActivities] = useState([]);
  const [voteResults, setVoteResults] = useState({ key: '', byActivity: {} });
  const currentVoteKey = `${tripId || ''}:${participantId || ''}`;
  const counts = voteResults.key === currentVoteKey ? voteResults.byActivity : {};
  const votesReady = voteResults.key === currentVoteKey;
  const latestLoadId = useRef(0);
  const [loading, setLoading] = useState(true);
  const [busyVote, setBusyVote] = useState('');
  const [pendingDelete, setPendingDelete] = useState(null);
  const [saving, setSaving] = useState(false);
  const [importOpen, setImportOpen] = useState(false);
  const [importing, setImporting] = useState(false);
  const [importFile, setImportFile] = useState(null);
  const importInput = useRef(null);
  const [form, setForm] = useState(() => recommendation ? {
    ...initialForm(),
    name: recommendation.name.slice(0, 120),
    category: recommendation.category,
    location: recommendation.address || recommendation.name,
    place: recommendation,
    ...hoursForPlace(recommendation)
  } : null);
  const [sort, setSort] = useState('priority');
  const [category, setCategory] = useState('All');
  const [error, setError] = useState('');
  const [scheduleError, setScheduleError] = useState('');
  const [message, setMessage] = useState('');
  const [budget, setBudget] = useState('50');
  const [unlimitedBudget, setUnlimitedBudget] = useState(false);
  const [hours, setHours] = useState('5');
  const [selection, setSelection] = useState(null);
  const [selecting, setSelecting] = useState(false);
  const [scheduleId, setScheduleId] = useState('');
  const [scheduleSource, setScheduleSource] = useState('list');
  const [scheduleTime, setScheduleTime] = useState(() => initialScheduleTime(tripStartDate, tripEndDate));
  const [travelMode, setTravelMode] = useState('Walk');
  const [scheduling, setScheduling] = useState(false);

  const loadActivities = useCallback(async (signal) => {
    const loadId = ++latestLoadId.current;
    try {
      const [list, schedule] = tripId
        ? await Promise.all([
            api(`/trips/${tripId}/activities/prioritized`, { signal }),
            api(`/trips/${tripId}/scheduled-activities`, { signal })
          ])
        : [[], []];
      const resultPairs = await Promise.all(list.map(async activity => {
        const query = participantId ? `?participantId=${encodeURIComponent(participantId)}` : '';
        const data = await api(`/trips/${tripId}/activities/${activity.id}/votes/results${query}`, { signal });
        return [activity.id, data];
      }));
      if (!signal?.aborted && loadId === latestLoadId.current) {
        setActivities(list);
        setScheduledActivities(schedule);
        setVoteResults({ key: currentVoteKey, byActivity: Object.fromEntries(resultPairs) });
        setError('');
      }
    } catch (err) {
      if (err.name !== 'AbortError' && !signal?.aborted && loadId === latestLoadId.current) {
        setError(err.message === 'Failed to fetch' ? `Cannot connect to ${API_BASE}. Check that the backend is running.` : err.message);
      }
    } finally {
      if (!signal?.aborted && loadId === latestLoadId.current) setLoading(false);
    }
  }, [tripId, participantId, currentVoteKey]);

  useEffect(() => {
    const controller = new AbortController();
    Promise.resolve().then(() => {
      if (!controller.signal.aborted) return loadActivities(controller.signal);
      return undefined;
    });
    return () => controller.abort();
  }, [loadActivities]);

  const displayed = useMemo(() => {
    const list = activities.filter(activity => category === 'All' || activity.category === category);
    if (sort === 'name') return [...list].sort((a, b) => a.name.localeCompare(b.name));
    if (sort === 'price') return [...list].sort((a, b) => a.estimatedCost - b.estimatedCost);
    return list;
  }, [activities, category, sort]);

  function handleLocationChange(location) {
    if (!location && form.id) {
      const original = activities.find(activity => activity.id === form.id);
      if (original) {
        setForm({ ...form, ...savedLocation(original) });
        return;
      }
    }
    setForm(f => ({ ...f, location, place: null, ...hoursForPlace(null) }));
  }

  function handlePlaceSelect(place) {
    setForm(f => ({ ...f, location: place.name, place, ...hoursForPlace(place) }));
  }

  function restoreGoogleHours() {
    setForm(f => ({ ...f, ...hoursForPlace(f.place) }));
  }

  function editActivity(activity) {
    setError('');
    setMessage('');
    setScheduleId('');
    setForm({
      id: activity.id,
      name: activity.name,
      category: activity.category,
      durationHours: durationInHours(activity.duration),
      estimatedCost: activity.estimatedCost,
      optional: activity.isOptional,
      ...savedLocation(activity)
    });
  }

  async function deleteActivity(activity) {
    setPendingDelete(null);
    setSaving(true);
    setError('');
    setMessage('');
    try {
      await api(`/trips/${tripId}/activities/${activity.id}`, { method: 'DELETE' });
      setSelection(null);
      setScheduleId('');
      setMessage('Activity deleted.');
      onScheduleChange?.();
      await loadActivities();
    } catch (err) { setError(err.message); }
    finally { setSaving(false); }
  }

  async function saveActivity(event) {
    event.preventDefault();
    setError(''); setMessage('');
    if (!form.place) {
      setError('Select a location from the suggestions.'); return;
    }
    const { latitude, longitude } = form.place;
    const cost = Number(form.estimatedCost);
    const duration = Number(form.durationHours);
    if (!form.name.trim() || !Number.isFinite(duration) || duration <= 0 || !Number.isFinite(cost) || cost < 0) {
      setError('Enter a name, a duration greater than zero and a non-negative cost.'); return;
    }
    if (form.dailyHours && Boolean(form.openingTime) !== Boolean(form.closingTime)) {
      setError('Add both opening and closing times, or leave both empty.'); return;
    }
    setSaving(true);
    try {
      const url = `/trips/${tripId}/activities`;
      await api(form.id ? `${url}/${form.id}` : url, {
        method: form.id ? 'PUT' : 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          name: form.name.trim(), category: form.category, durationHours: duration,
          estimatedCost: cost, latitude, longitude, optional: form.optional,
          weeklyHours: form.dailyHours ? null : form.weeklyHours,
          openingTime: form.dailyHours && form.openingTime ? toTimeSpan(form.openingTime) : null,
          closingTime: form.dailyHours && form.closingTime ? toTimeSpan(form.closingTime) : null
        })
      });
      setForm(null);
      setSelection(null);
      setMessage(form.id ? 'Activity updated.' : 'Activity added to this trip.');
      if (form.id) onScheduleChange?.();
      await loadActivities();
    } catch (err) { setError(err.message); }
    finally { setSaving(false); }
  }

  async function importActivities(event) {
    event.preventDefault();
    setError(''); setMessage('');
    if (!importFile || !tripId || importing) return;
    if (importFile.size === 0) {
      setError('Choose a JSON file that is not empty.'); return;
    }
    const body = new FormData();
    body.append('file', importFile);
    setImporting(true);
    try {
      const imported = await api(`/trips/${tripId}/activities/import`, {
        method: 'POST', body
      });
      setSelection(null);
      setCategory('All');
      setImportFile(null);
      if (importInput.current) importInput.current.value = '';
      setMessage(imported.length === 0
        ? 'The file contained no activities.'
        : `${imported.length} ${imported.length === 1 ? 'activity imported' : 'activities imported'} into this trip.`);
      await loadActivities();
    } catch (err) {
      setError(err.message === 'Failed to fetch' ? 'Cannot connect to the server. Check that the backend is running.' : err.message);
    } finally { setImporting(false); }
  }

  async function castVote(activityId, voteType) {
    if (!participantId) { setError('Choose a participant before voting.'); return; }
    setBusyVote(activityId); setError(''); setMessage('');
    const previous = counts[activityId]?.participantVote;
    const removing = previous === voteType;
    try {
      await api(`/trips/${tripId}/activities/${activityId}/votes/${participantId}`, removing
        ? { method: 'DELETE' }
        : { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ voteType }) });
      setSelection(null);
      await loadActivities();
    } catch (err) { setError(err.message); }
    finally { setBusyVote(''); }
  }

  async function selectActivities(event) {
    event.preventDefault();
    setError(''); setMessage('');
    const budgetValue = Number(budget);
    const hoursValue = Number(hours);
    if ((!unlimitedBudget && (budget.trim() === '' || !Number.isFinite(budgetValue) || budgetValue < 0)) ||
        hours.trim() === '' || !Number.isFinite(hoursValue) || hoursValue < 0) {
      setError('Enter non-negative hours and a budget, or choose No budget limit.'); return;
    }
    setSelecting(true);
    try {
      const query = new URLSearchParams({ hours: String(hoursValue) });
      if (!unlimitedBudget) query.set('budget', String(budgetValue));
      const result = await api(`/trips/${tripId}/activities/selected?${query}`);
      setSelection(result);
    } catch (err) { setError(err.message); }
    finally { setSelecting(false); }
  }

  async function scheduleActivity(event, activityId) {
    event.preventDefault();
    if (!scheduleTime) {
      setScheduleError('Choose a date and time.'); return;
    }
    setScheduleError('');
    setScheduling(true); setError(''); setMessage('');
    try {
      const scheduled = await api(`/trips/${tripId}/scheduled-activities`, {
        method: 'POST', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ activityId, startTime: scheduleTime, travelMode })
      });
      setScheduledActivities(entries => [...entries, scheduled]);
      setMessage('Activity scheduled successfully.');
      setScheduleId('');
      onScheduleChange?.();
    } catch (err) { setScheduleError(err.message); }
    finally { setScheduling(false); }
  }

  const selectedCost = selection?.reduce((sum, activity) => sum + activity.estimatedCost, 0) ?? 0;
  const selectedHours = selection?.reduce((sum, activity) => sum + durationInHours(activity.duration), 0) ?? 0;

  function schedulesFor(activityId) {
    return scheduledActivities.filter(entry => entry.activity?.id === activityId)
      .sort((a, b) => a.startTime.localeCompare(b.startTime));
  }

  function renderScheduleStatus(activityId) {
    const entries = schedulesFor(activityId);
    if (entries.length === 0) return null;
    return (
      <div className="ap-scheduled-status">
        {entries.map(entry => (
          <div key={entry.id} className="ap-scheduled-entry">
            <span>Scheduled: {formatScheduleRange(entry.startTime, entry.endTime)}</span>
            {onOpenCalendar && <button type="button" className="btn-secondary ap-calendar-shortcut"
              onClick={() => onOpenCalendar(entry.startTime.slice(0, 10))}>View in Calendar</button>}
          </div>
        ))}
      </div>
    );
  }

  function renderScheduleForm(activityId) {
    const alreadyScheduled = schedulesFor(activityId).some(entry => entry.startTime.slice(0, 16) === scheduleTime);
    return (
                  <form onChange={() => setScheduleError('')} onSubmit={event => scheduleActivity(event, activityId)} className="form-grid ap-schedule-form">
                    <label>Date and Time
                      <input type="datetime-local" value={scheduleTime} disabled={scheduling}
                             min={tripStartDate ? `${tripStartDate.slice(0, 10)}T00:00` : undefined}
                             max={tripEndDate ? `${tripEndDate.slice(0, 10)}T23:59` : undefined}
                             onChange={e => setScheduleTime(e.target.value)} required />
                    </label>
                    <TravelModeSelect value={travelMode} onChange={setTravelMode} disabled={scheduling} />
                    {scheduleError && <div className="error-banner" role="alert">{scheduleError}</div>}
                    <TravelTimePreview tripId={tripId} activityId={activityId} startTime={scheduleTime} travelMode={travelMode} />
                    {alreadyScheduled && <p className="text-muted" role="status">This activity is already scheduled at this time. Choose another time or edit it in Calendar.</p>}
                    <button className="btn-primary" type="submit" disabled={scheduling || alreadyScheduled}>
                      {scheduling ? 'Scheduling...' : 'Add to Calendar'}
                    </button>
                  </form>
    );
  }

  const scheduledEdit = Boolean(form?.id && schedulesFor(form.id).length);

  return (
      <section className="ap-shell" aria-label="Activities and voting">
        {pendingDelete && (
          <ConfirmDialog fromPointer={pendingDelete.fromPointer}
                         title="Delete activity?" confirmLabel="Delete activity" danger
                         onCancel={() => setPendingDelete(null)}
                         onConfirm={() => deleteActivity(pendingDelete.activity)}>
            Delete “{pendingDelete.activity.name}” from this trip? This will also remove its votes and calendar entries. This action cannot be undone.
          </ConfirmDialog>
        )}

        {error && <div className="error-banner" role="alert">{error}</div>}
      {message && (
        <p className="text-muted" role="status">
          {message}
          {message === 'Activity scheduled successfully.' && onOpenCalendar && (
            <> <button type="button" className="btn-secondary ap-calendar-link"
                        onClick={() => onOpenCalendar(scheduleTime.slice(0, 10))}>Open Calendar</button></>
          )}
        </p>
      )}

      {form && (
        <form onSubmit={saveActivity} className="form-grid ap-activity-form">
          <h3>{form.id ? 'Edit Activity' : 'Add Activity'}</h3>
          {scheduledEdit && (
            <p className="text-muted">Remove this activity from the calendar before changing its location, duration or opening hours.</p>
          )}
          <div className="related-fields">
            <label className="form-field">Activity Name
            <input aria-label="Activity name" autoFocus value={form.name}
                   onChange={e => setForm(f => ({ ...f, name: e.target.value }))} maxLength={120} required />
            </label>
            <label className="form-field">Category
            <select aria-label="Activity category" value={form.category}
                    onChange={e => setForm(f => ({ ...f, category: e.target.value }))}>
              {CATEGORIES.map(name => <option value={name} key={name}>{name}</option>)}
            </select>
            </label>
          </div>
          <div className="related-fields">
          <label className="form-field">Duration (hours)
          <input disabled={scheduledEdit} aria-label="Duration in hours" type="number" min="0" step="any"
                 value={form.durationHours}
                 onChange={e => setForm(f => ({ ...f, durationHours: e.target.value }))} required />
          </label>
          <label className="form-field">Estimated Cost (€)
          <input aria-label="Estimated cost in euros" type="number" min="0" step="any"
                 value={form.estimatedCost}
                 onChange={e => setForm(f => ({ ...f, estimatedCost: e.target.value }))} required />
          </label>
          </div>
          <div className="field-with-help">
          <label className="ap-checkbox">
            <input type="checkbox" checked={form.optional}
                   onChange={e => setForm(f => ({ ...f, optional: e.target.checked }))} />
            Optional Activity
          </label>
          <HelpTip label="About optional activities">This is a planning label. Marking an activity as required does not guarantee its inclusion in automatic selections or routes.</HelpTip>
          </div>
          {form.id && form.place && !form.location && (
            <a href={`https://www.google.com/maps/search/?api=1&query=${form.place.latitude}%2C${form.place.longitude}`}
               target="_blank" rel="noopener noreferrer">
              View saved location on Google Maps
            </a>
          )}
          {!scheduledEdit && <PlaceAutocomplete
            apiBase={API_BASE}
            includeHours
            label="Location"
            placeholder={form.id ? 'Keep saved location or search for a new one' : 'Search for a place or address'}
            value={form.location}
            onValueChange={handleLocationChange}
            onSelect={handlePlaceSelect}
            required={!form.id}
          />}
          {form.place && !form.editingHours && (
            <>
              {form.weeklyHours ? (
                <WeeklyHours periods={form.weeklyHours} defaultOpen />
              ) : form.openingTime ? (
                <p>Open daily {form.openingTime}–{form.closingTime}</p>
              ) : (
                <p className="text-muted">No opening hours set.</p>
              )}
              <button type="button" className="btn-secondary" disabled={scheduledEdit}
                      onClick={() => setForm(f => ({ ...f, editingHours: true }))}>
                Edit opening hours
              </button>
            </>
          )}
          {form.place && form.editingHours && form.place.weeklyHours && (
            <div>
              <button type="button" className="btn-secondary" onClick={restoreGoogleHours}>
                Restore Google opening hours
              </button>
            </div>
          )}
          {form.place && form.editingHours && !form.dailyHours && (
            <WeeklyHours periods={form.weeklyHours ?? []}
                         onUseDaily={() => setForm(f => ({ ...f, dailyHours: true }))}
                         onChange={weeklyHours => setForm(f => ({ ...f, weeklyHours }))} />
          )}
          {form.place && form.editingHours && form.dailyHours && <details className="ap-advanced" open>
            <summary>Opening Hours (optional)</summary>
            <p className="text-muted">Enter both times, or leave both empty if there are no opening-hour restrictions.</p>
            <div className="form-grid ap-advanced-fields">
              <label>Opening Time
                <input type="time" step="any" value={form.openingTime}
                       onChange={e => setForm(f => ({ ...f, openingTime: e.target.value }))} />
              </label>
              <label>Closing Time
                <input type="time" step="any" value={form.closingTime}
                       onChange={e => setForm(f => ({ ...f, closingTime: e.target.value }))} />
              </label>
            </div>
            <button type="button" className="btn-secondary"
                    onClick={() => setForm(f => ({ ...f, dailyHours: false, weeklyHours: f.weeklyHours ?? [] }))}>
              Set hours by day
            </button>
          </details>}
          <div className="ap-actions">
            <button type="submit" className="btn-primary" disabled={saving || !tripId || !form.place}>
              {saving ? 'Saving...' : form.id ? 'Save Changes' : 'Save Activity'}
            </button>
            <button type="button" className="btn-secondary" disabled={saving} onClick={() => { setForm(null); setError(''); }}>Cancel</button>
          </div>
        </form>
      )}

      <div className="ap-toolbar">
        {!form && (
          <button type="button" className="btn-primary" disabled={saving}
                  onClick={() => { setError(''); setMessage(''); setForm(initialForm()); }}>
            Add Activity
          </button>
        )}

        <button type="button" className="ap-import-toggle" aria-expanded={importOpen}
                aria-controls="activity-import" onClick={() => setImportOpen(open => !open)}>
          <span aria-hidden="true">{importOpen ? '▼' : '▶'}</span> Import from JSON
        </button>
      </div>

      <form id="activity-import" hidden={!importOpen} onSubmit={importActivities}
            className="ap-import-form" aria-label="Import activities">
        <label htmlFor="activity-import-file">Import Activities from JSON</label>
        <p id="activity-import-help" className="text-muted">
          Choose a JSON file containing a list of activities. Imported activities are added to this trip.
        </p>
        <div className="ap-import-controls">
          <input id="activity-import-file" ref={importInput} type="file" accept=".json,application/json"
                 aria-describedby="activity-import-help" disabled={importing} required
                 onChange={event => setImportFile(event.target.files?.[0] ?? null)} />
          <button type="submit" className="btn-secondary" disabled={importing || !importFile || !tripId}>
            {importing ? 'Importing...' : 'Import Activities'}
          </button>
        </div>
      </form>

      <h3>Suggested Activities ({activities.length})</h3>
      <div className="ap-filter-row">
        <label className="ap-filter-field">Category
        <select aria-label="Filter by category" value={category} onChange={e => setCategory(e.target.value)}>
          <option value="All">All Categories</option>
          {CATEGORIES.map(name => <option value={name} key={name}>{name}</option>)}
        </select>
        </label>
        <label className="ap-filter-field">Sort By
        <select aria-label="Sort activities" value={sort} onChange={e => setSort(e.target.value)}>
          <option value="priority">Sort: Votes</option>
          <option value="name">Sort: Name</option>
          <option value="price">Sort: Cost</option>
        </select>
        </label>
      </div>
      {loading && <p className="text-muted ap-empty">Loading activities...</p>}
      {!loading && activities.length === 0 && <p className="text-muted ap-empty">No activities added yet.</p>}
      {!loading && activities.length > 0 && displayed.length === 0 && (
        <p className="text-muted ap-empty">No activities in this category.</p>
      )}

      {!loading && displayed.length > 0 && (
        <ul className="list ap-activities">
          {displayed.map(activity => {
            const up = counts[activity.id]?.upvotes ?? 0;
            const down = counts[activity.id]?.downvotes ?? 0;
            const userVote = counts[activity.id]?.participantVote;
            return (
              <li key={activity.id} className="list-item ap-activity-row">
                <div className="ap-activity-details">
                  <strong>{activity.name}</strong>
                  <div className="text-muted">
                    {activity.category} · {formatDuration(activity.duration)} · {formatMoney(activity.estimatedCost)}
                    {!activity.isOptional && ' · Required'}
                    {activity.openingTime && ` · Open ${activity.openingTime.slice(0, 5)}–${activity.closingTime?.slice(0, 5)}`}
                  </div>
                  {activity.weeklyHours && <WeeklyHours periods={activity.weeklyHours} />}
                  {renderScheduleStatus(activity.id)}
                  <div className="ap-votes" role="group" aria-label={`Votes for ${activity.name}`}>
                    <button type="button" className={`btn-secondary${userVote === 'Upvote' ? ' ap-voted' : ''}`}
                            aria-label={`Upvote, ${up} votes`} aria-pressed={userVote === 'Upvote'} disabled={!participantId || !votesReady || busyVote === activity.id}
                            onClick={() => castVote(activity.id, 'Upvote')}>
                      👍 {up}
                    </button>
                    <button type="button" className={`btn-secondary${userVote === 'Downvote' ? ' ap-voted' : ''}`}
                            aria-label={`Downvote, ${down} votes`} aria-pressed={userVote === 'Downvote'} disabled={!participantId || !votesReady || busyVote === activity.id}
                            onClick={() => castVote(activity.id, 'Downvote')}>
                      👎 {down}
                    </button>
                  </div>
                </div>
                <div className="ap-actions">
                  <button type="button" className="btn-secondary" disabled={saving || scheduling || !!form}
                          onClick={() => editActivity(activity)}>Edit</button>
                  <button type="button" className="btn-secondary btn-danger" disabled={saving || scheduling || !!form}
                          onClick={event => setPendingDelete({ activity, fromPointer: event.detail > 0 })}>Delete</button>
                  <button type="button" className="btn-primary ap-schedule-toggle"
                          disabled={scheduling || saving || !!form?.id}
                          onClick={() => { setScheduleError(''); setScheduleSource('list'); setScheduleId(id => scheduleSource === 'list' && id === activity.id ? '' : activity.id); }}>
                    {scheduleSource === 'list' && scheduleId === activity.id ? 'Cancel' : schedulesFor(activity.id).length > 0 ? 'Schedule Again' : 'Schedule'}
                  </button>
                </div>
                {scheduleSource === 'list' && scheduleId === activity.id && (
                  renderScheduleForm(activity.id)
                )}
              </li>
            );
          })}
        </ul>
      )}

        <h3>Suggest a Set of Activities</h3>
        <p className="text-muted">Activities with higher voting priority are selected first, while keeping the total cost and duration within your limits.</p>

        <form onSubmit={selectActivities} className="form-grid ap-selection-form">
          <label className="ap-checkbox">
            <input type="checkbox" checked={unlimitedBudget}
                   onChange={event => {
                     setUnlimitedBudget(event.target.checked);
                     setSelection(null);
                   }} />
            No budget limit
          </label>
          {unlimitedBudget ? (
            <p className="text-muted" role="status">Only available time limits this selection.</p>
          ) : (
            <>
              <label htmlFor="selection-budget">Maximum Budget (€)</label>
              <input
                  id="selection-budget"
                  type="number"
                  min="0"
                  step="any"
                  value={budget}
                  onChange={e => setBudget(e.target.value)}
                  required
              />
            </>
          )}

          <label htmlFor="selection-hours">Available Hours</label>
          <input
              id="selection-hours"
              type="number"
              min="0"
              step="any"
              value={hours}
              onChange={e => setHours(e.target.value)}
              required
          />

          <button
              type="submit"
              className="btn-primary"
              disabled={selecting || activities.length === 0}
          >
            {selecting ? 'Selecting...' : 'Suggest Activities'}
          </button>
        </form>
      {selection && (
        <div className="ap-selection-results">
          <h3>Suggested Selection ({selection.length})</h3>
          <p className="text-muted">Total: {formatMoney(selectedCost)} · {selectedHours.toFixed(1)} hours</p>
          {selection.length === 0 ? <p className="text-muted">No activities fit these limits.</p> : (
            <ul className="list">
              {selection.map(activity => (
                <li className="list-item ap-selection-row" key={activity.id}>
                  <div><span>{activity.name}</span>{renderScheduleStatus(activity.id)}</div>
                  <span className="text-muted">{formatMoney(activity.estimatedCost)} · {formatDuration(activity.duration)}</span>
                  <button type="button" className="btn-secondary"
                          disabled={scheduling}
                          onClick={() => { setScheduleError(''); setScheduleSource('selection'); setScheduleId(id => scheduleSource === 'selection' && id === activity.id ? '' : activity.id); }}>
                    {scheduleSource === 'selection' && scheduleId === activity.id ? 'Cancel' : schedulesFor(activity.id).length > 0 ? 'Schedule Again' : 'Schedule'}
                  </button>
                  {scheduleSource === 'selection' && scheduleId === activity.id && renderScheduleForm(activity.id)}
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </section>
  );
}
