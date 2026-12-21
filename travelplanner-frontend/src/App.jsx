import { useState, useRef, useEffect } from 'react';
import { API_BASE } from './apiConfig';
import './App.css';
import ActivitiesPanel from './components/ActivitiesPanel';
import TravelModeSelect from './components/TravelModeSelect';
import CalendarPanel from './components/CalendarPanel';
import ApplyRouteButton from './components/ApplyRouteButton';
import { routeDetails, tripDate } from './routeSchedule';
import useTripSchedule from './useTripSchedule';
import HistoryPanel from './components/HistoryPanel';
import SummaryPanel from './components/SummaryPanel';
import BudgetAlerts from './components/BudgetAlerts';
import SettlementsPanel from './components/SettlementsPanel';
import ChecklistPanel from './components/ChecklistPanel';
import RecommendationsPanel from './components/RecommendationsPanel';
import PlaceAutocomplete from './components/PlaceAutocomplete';
import { readError } from './apiError';
import HelpTip from './components/HelpTip';
import AuthPanel from './components/AuthPanel';
import TripMenu from './components/TripMenu';
import CategoryBars from './components/CategoryBars';
import { getAuth, saveAuth, clearAuth, installAuthFetch } from './auth';

installAuthFetch(API_BASE);

const INITIAL_EXPENSE_FORM = { amount: '', category: 'Food', participantId: '' };

const TAB_ITEMS = [
  { id: 'overview', label: 'Home' },
  { id: 'participants', label: 'People' },
  { id: 'categories', label: 'Budget limits' },
  { id: 'expenses', label: 'Expenses' },
  { id: 'activities', label: 'Things to do' },
  { id: 'itinerary', label: 'Route generator' },
  { id: 'calendar', label: 'Calendar' },
  { id: 'settlements', label: 'Balances' },
  { id: 'recommendations', label: 'Recommendations' },
  { id: 'checklist', label: 'Packing list' },
  { id: 'history', label: 'Version history' },
  { id: 'summary', label: 'Summary & PDF' }
];

export default function App() {
  const [currentTrip, setCurrentTrip] = useState(null);
  const [{ activeTab, recommendation }, setTab] = useState({ activeTab: 'overview' });
  function setActiveTab(activeTab, recommendation) {
    setTab({ activeTab, recommendation });
  }
  const [activeParticipantId, setActiveParticipantId] = useState('');
  const [scheduleRevision, setScheduleRevision] = useState(0);
  const { entries: schedule, error: scheduleError } = useTripSchedule(currentTrip?.id, activeTab, scheduleRevision);
  const refreshSchedule = () => setScheduleRevision(value => value + 1);
  const [calendarFocus, setCalendarFocus] = useState('');
  const [codeCopied, setCodeCopied] = useState(false);

  const [loading, setLoading] = useState(false);
  const [errorMessage, setErrorMessage] = useState('');

  const [createForm, setCreateForm] = useState({ name: '', destination: '', destinationLatitude: null, destinationLongitude: null, startDate: '', endDate: '', organizerName: '' });
  const [joinForm, setJoinForm] = useState({ inviteCode: '', participantName: '' });

  const [summary, setSummary] = useState(null);
  const [expenseForm, setExpenseForm] = useState(INITIAL_EXPENSE_FORM);

  const [categoryLimits, setCategoryLimits] = useState({ Food: '', Transport: '', Activities: '', Accommodation: '' });

  const [planForm, setPlanForm] = useState({ startLocation: '', startPlace: null, startTime: '', travelMode: 'Walk', changedBy: 'Organizer' });
  const [planResult, setPlanResult] = useState([]);

  const sessionRef = useRef(0);
  const requestIdRef = useRef(0);
  const [auth, setAuthState] = useState(getAuth());
  const [authChecked, setAuthChecked] = useState(() => !getAuth());
  const [myTrips, setMyTrips] = useState(null);
  const [myTripsError, setMyTripsError] = useState('');
  const [myTripsReload, setMyTripsReload] = useState(0);
  useEffect(() => {
    if (authChecked) return;
    let cancelled = false;
    fetch(`${API_BASE}/auth/me`)
      .then(res => {
        if (cancelled) return;
        if (res.status === 401) {
          clearAuth();
          setAuthState(null);
        }
      })
      .catch(() => { /* network error: keep the session, do not log out */ })
      .finally(() => { if (!cancelled) setAuthChecked(true); });
    return () => { cancelled = true; };
  }, []);
  function logout() {
    sessionRef.current += 1;
    requestIdRef.current += 1;
    clearAuth();
    setAuthState(null);
    setCurrentTrip(null);
    setMyTrips(null);
    setMyTripsError('');
    setActiveParticipantId('');
  }
  useEffect(() => {
    if (!auth || !authChecked || currentTrip) return;
    let cancelled = false;
    const session = sessionRef.current;
    fetch(`${API_BASE}/trip/mine`)
      .then(async res => {
        if (!res.ok) throw new Error(await readError(res));
        return res.json();
      })
      .then(list => {
        if (!cancelled && session === sessionRef.current) {
          setMyTrips(list);
          setMyTripsError('');
        }
      })
      .catch(err => {
        if (!cancelled && session === sessionRef.current) {
          setMyTripsError(err.message || 'Could not load your trips.');
        }
      });
    return () => { cancelled = true; };
  }, [auth, authChecked, currentTrip, myTripsReload]);

  async function openMyTrip(id, participantId) {
    const session = sessionRef.current;
    setErrorMessage('');
    try {
      const res = await fetch(`${API_BASE}/trip/${id}`);
      if (!res.ok) throw new Error(await readError(res));
      const data = await res.json();
      if (session !== sessionRef.current) return;
      handleTripLoaded(data, '', participantId);
    } catch (err) {
      if (session === sessionRef.current) setErrorMessage(err.message);
    }
  }

  let lastTripId = null;
  try { lastTripId = localStorage.getItem('tp_last_trip'); } catch { /* ignore */ }
  const lastTrip = (myTrips || []).find(t => t.id === lastTripId);

  const today = new Date().toLocaleDateString('en-CA');

  function handleTripLoaded(tripData, preferredParticipantName = '', preferredParticipantId = '') {
    try { localStorage.setItem('tp_last_trip', tripData.id); } catch { /* ignore */ }
    const people = Object.values(tripData?.participants || []);

    const preferred = preferredParticipantName
        ? people.filter(
            person => person.name.toLowerCase() === preferredParticipantName.toLowerCase()
        ).at(-1)
        : null;
    const byId = preferredParticipantId
        ? people.find(person => person.id === preferredParticipantId)
        : null;

    const selected =
        byId ||
        preferred ||
        people.find(person => person.id === activeParticipantId) ||
        people[0];

    setActiveParticipantId(selected?.id || '');
    setCurrentTrip(tripData);
    refreshSchedule();
    setActiveTab('overview');
    setExpenseForm(INITIAL_EXPENSE_FORM);
    setSummary(null);
    setPlanResult([]);
    setPlanForm(prev => ({ ...prev, startLocation: '', startPlace: null, travelMode: 'Walk', startTime: `${tripData.startDate.slice(0, 10)}T09:00` }));
    setCalendarFocus('');
    setErrorMessage('');

    if (tripData?.budget?.categoryLimits) {
      setCategoryLimits(prev => ({
        ...prev,
        ...tripData.budget.categoryLimits
      }));
    }

    if (tripData?.id && tripData?.inviteCode) {
      fetchTripDetails(tripData.id, tripData.inviteCode);
    }
  }
    async function handleVersionRestored(session) {
      if (!currentTrip?.id || session !== sessionRef.current) return;
      try {
        const res = await fetch(`${API_BASE}/trip/${currentTrip.id}`);
        if (!res.ok) throw new Error(await readError(res));
        const freshTrip = await res.json();
        if (session !== sessionRef.current) return;
        setCategoryLimits({ Food: '', Transport: '', Activities: '', Accommodation: '' });
        handleTripLoaded(freshTrip);
      } catch (err) {
        if (session === sessionRef.current) {
          setActiveTab('overview');
          setErrorMessage('Failed to reload the restored trip: ' + err.message);
        }
      }
    }

  async function handleCreateTrip(e) {
    e.preventDefault();
    const name = createForm.name.trim();
    const destination = createForm.destination.trim();
    const organizerName = auth.displayName;

    if (!name || !destination || !organizerName || !createForm.startDate || !createForm.endDate) {
      setErrorMessage('Please fill out all required trip fields.');
      return;
    }

    const startUtc = new Date(`${createForm.startDate}T00:00:00Z`).getTime();
    const endUtc = new Date(`${createForm.endDate}T00:00:00Z`).getTime();
    if (isNaN(startUtc) || isNaN(endUtc) || endUtc < startUtc) {
      setErrorMessage('End date cannot be earlier than start date.');
      return;
    }

    const session = sessionRef.current;
    setLoading(true);
    setErrorMessage('');

    try {
      const res = await fetch(`${API_BASE}/trip/create`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ ...createForm, name, destination, organizerName })
      });
      if (!res.ok) throw new Error(await readError(res));
      const data = await res.json();
      if (session !== sessionRef.current) return;
      handleTripLoaded(data, organizerName);
      setCreateForm({ name: '', destination: '', destinationLatitude: null, destinationLongitude: null, startDate: '', endDate: '', organizerName: '' });
    } catch (err) {
      if (session === sessionRef.current) setErrorMessage(err.message);
    } finally {
      setLoading(false);
    }
  }

    async function findMyParticipantId(tripId) {
    try {
      const res = await fetch(`${API_BASE}/trip/mine`);
      if (!res.ok) return '';
      const trips = await res.json();
      return trips.find(t => t.id === tripId)?.participantId || '';
    } catch {
      return '';
    }
  }

    async function handleJoinTrip(e) {
    e.preventDefault();
    const inviteCode = joinForm.inviteCode.trim();
    const participantName = auth.displayName;

    if (!inviteCode || inviteCode.length < 3) {
      setErrorMessage('Please provide a valid invite code.');
      return;
    }
    if (!participantName) {
      setErrorMessage('Please enter your participant name.');
      return;
    }

    const session = sessionRef.current;
    setLoading(true);
    setErrorMessage('');

    try {
      const res = await fetch(`${API_BASE}/trip/join`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ inviteCode, participantName, linkToAccount: true })
      });
      if (!res.ok) throw new Error(await readError(res));
      const data = await res.json();
      if (session !== sessionRef.current) return;

      const myParticipantId = await findMyParticipantId(data.id);
      if (session !== sessionRef.current) return;
      setJoinForm({ inviteCode: '', participantName: '' });

      if (!myParticipantId) {
        setMyTrips(null);
        setMyTripsReload(n => n + 1);
        setErrorMessage('You joined the trip, but we could not select your participant. Open the trip from Your trips.');
        return;
      }

      handleTripLoaded(data, '', myParticipantId);
    } catch (err) {
      if (session === sessionRef.current) setErrorMessage(err.message);
    } finally {
      setLoading(false);
    }
  }

  async function fetchTripDetails(tripId, tripCode) {
    if (!tripId || !tripCode) return;

    const currentRequestId = ++requestIdRef.current;
    setErrorMessage('');

    try {
      const results = await Promise.allSettled([
        fetch(`${API_BASE}/budget/summary?tripCode=${tripCode}`).then(async res => {
          if (!res.ok) throw new Error(await readError(res));
          return res.json();
        }),
        fetch(`${API_BASE}/plan/${tripId}`).then(async res => {
          if (!res.ok) throw new Error(await readError(res));
          return res.json();
        })
      ]);

      if (currentRequestId !== requestIdRef.current) return;

      if (results[0].status === 'fulfilled') setSummary(results[0].value);
      if (results[1].status === 'fulfilled') setPlanResult(results[1].value);

      const failedCount = results.filter(r => r.status === 'rejected').length;
      if (failedCount > 0) {
        setErrorMessage('Warning: Some trip details failed to synchronize from the server.');
      }
    } catch (err) {
      if (currentRequestId === requestIdRef.current) {
        setErrorMessage('Failed to load trip details: ' + err.message);
      }
    }
  }

 async function handleAddExpense(e) {
  e.preventDefault();
  if (!currentTrip?.inviteCode || !currentTrip?.id) {
    setErrorMessage('No active trip selected.');
    return;
  }

  const amountText = String(expenseForm.amount).trim();
  if (!/^\d+(\.\d{1,2})?$/.test(amountText) || parseFloat(amountText) <= 0) {
    setErrorMessage('Enter an amount greater than 0 with at most 2 decimal places.');
    return;
  }
  const amountNum = parseFloat(amountText);

  if (!expenseForm.participantId) {
    setErrorMessage('Please select who paid for the expense.');
    return;
  }

  // limits are only known once the summary has loaded
  const limitMissing = Boolean(summary?.results) &&
    !summary.results.some(r => r.category === expenseForm.category);

  const session = sessionRef.current;
  setLoading(true);
  setErrorMessage('');

  try {
    const res = await fetch(`${API_BASE}/budget/expense`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        tripCode: currentTrip.inviteCode,
        amount: amountNum,
        category: expenseForm.category,
        participantId: expenseForm.participantId
      })
    });
    if (!res.ok) throw new Error(await readError(res));
    if (session !== sessionRef.current) return;

    const newExpense = {
      amount: amountNum,
      category: expenseForm.category,
      date: new Date().toISOString(),
      participant: currentTrip.participants[expenseForm.participantId] || { name: 'Unknown' }
    };

    setCurrentTrip(prev => ({
      ...prev,
      budget: {
        ...prev.budget,
        expenses: [...(prev.budget?.expenses || []), newExpense]
      }
    }));

    setExpenseForm(prev => ({ ...prev, amount: '' }));
    await fetchTripDetails(currentTrip.id, currentTrip.inviteCode);

    if (limitMissing) {
      setErrorMessage(`Warning: the expense was saved, but ${expenseForm.category} has no limit set, so it will not show in the budget status. Set a limit on the Categories tab.`);
    }
  } catch (err) {
    if (session === sessionRef.current) setErrorMessage(err.message);
  } finally {
    setLoading(false);
  }
}

  async function handleSetLimits(e) {
    e.preventDefault();
    if (!currentTrip?.inviteCode || !currentTrip?.id) return;

    const sanitizedLimits = {};
    for (const [cat, val] of Object.entries(categoryLimits)) {
      if (val === '' || val === null || isNaN(val) || Number(val) < 0) {
        setErrorMessage(`Invalid limit for category ${cat}. Limits must be numeric and non-negative.`);
        return;
      }
      sanitizedLimits[cat] = Number(val);
    }

    const session = sessionRef.current;
    setLoading(true);
    setErrorMessage('');

    try {
      const res = await fetch(`${API_BASE}/budget/limits`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          tripCode: currentTrip.inviteCode,
          categoryLimits: sanitizedLimits
        })
      });
      if (!res.ok) throw new Error(await readError(res));
      if (session !== sessionRef.current) return;

      await fetchTripDetails(currentTrip.id, currentTrip.inviteCode);
    } catch (err) {
      if (session === sessionRef.current) setErrorMessage(err.message);
    } finally {
      setLoading(false);
    }
  }

async function handleGeneratePlan(e) {
  e.preventDefault();
  if (!currentTrip?.id || !currentTrip?.inviteCode) return;

  if (!planForm.startPlace) {
    setErrorMessage('Select a starting location from the suggestions.');
    return;
  }
  if (!planForm.startTime) {
    setErrorMessage('Start time is required.');
    return;
  }

  const session = sessionRef.current;
  setLoading(true);
  setErrorMessage('');

  try {
    const res = await fetch(`${API_BASE}/plan/${currentTrip.id}/generate`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        startLatitude: planForm.startPlace.latitude,
        startLongitude: planForm.startPlace.longitude,
        startTime: planForm.startTime,
        travelMode: planForm.travelMode,
        changedBy: Object.values(currentTrip.participants || {}).find(p => p.id === activeParticipantId)?.name || planForm.changedBy
      })
    });
    if (!res.ok) throw new Error(await readError(res));
    const data = await res.json();
    if (session !== sessionRef.current) return;
    setPlanResult(data);
    await fetchTripDetails(currentTrip.id, currentTrip.inviteCode);

    if (data.length === 0) {
      setErrorMessage('Warning: no visits could be scheduled. Add activities first, or check their opening hours and the start time.');
    }
  } catch (err) {
    if (session === sessionRef.current) setErrorMessage(err.message);
  } finally {
    setLoading(false);
  }
}

  const now = new Date();
  const nextEntry = schedule?.find(entry => new Date(entry.endTime) > now);
  const calendarStatus = scheduleError ? 'Calendar unavailable.' : !schedule ? 'Loading calendar...'
    : schedule.length ? 'No upcoming activities.' : 'Nothing planned yet.';

  function openCalendar(date) {
    setCalendarFocus(date.slice(0, 10));
    setActiveTab('calendar');
  }

  const participantsList = Object.values(currentTrip?.participants || {});
  const expensesList = currentTrip?.budget?.expenses || [];
  const categoryResults = summary?.results || null;
  const totalSpent = summary?.totalSpent ?? 0;
  const totalPlanned = categoryResults ? categoryResults.reduce((acc, r) => acc + r.limit, 0) : Object.values(categoryLimits).reduce((a, b) => a + Number(b), 0);
  const costPerPerson = summary?.costPerPerson ?? 0;
  if (!authChecked) {
    return <div className="page"><p className="text-muted">Checking your session...</p></div>;
  }
  if (!auth) {
    return <AuthPanel apiBase={API_BASE} onAuth={a => { sessionRef.current += 1; saveAuth(a); setAuthState(a); }} />;
  }

  function copyInviteCode() {
    const text = `Join my trip "${currentTrip.name}" in Travel Planner with the code ${currentTrip.inviteCode}`;
    const done = () => {
      setCodeCopied(true);
      setTimeout(() => setCodeCopied(false), 2500);
    };
    if (navigator.clipboard?.writeText) {
      navigator.clipboard.writeText(text).then(done).catch(() => {
        setErrorMessage(`Could not copy automatically. The invite code is ${currentTrip.inviteCode}.`);
      });
    } else {
      setErrorMessage(`The invite code is ${currentTrip.inviteCode}.`);
    }
  }

  const header = (
    <header className="site-header">
      <button type="button" className="brand" onClick={() => setCurrentTrip(null)}>
        <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M21 3 3 10.5l7 3 3 7z" /></svg>
        Travel Planner
      </button>
      <div className="header-actions">
        <span>{auth.displayName}</span>
        {currentTrip && <button type="button" className="btn-light" onClick={() => setCurrentTrip(null)}>My trips</button>}
        <button type="button" className="btn-light" onClick={logout}>Log out</button>
      </div>
    </header>
  );

  if (!currentTrip) {
    return (
      <>
        {header}
        <main className="page">
          <div>
            <h1 className="greeting">Hey {auth.displayName}, where to next?</h1>
            <p className="subtitle">Pick up a trip you already have, or start a new one with friends.</p>
          </div>

          <section className="card">
            <h2>Your trips</h2>
            {lastTrip && (
              <p style={{ marginBottom: 16 }}>
                <button className="btn-primary" onClick={() => openMyTrip(lastTrip.id, lastTrip.participantId)}>
                  Continue: {lastTrip.name}
                </button>
              </p>
            )}
            {myTripsError ? (
              <p className="text-muted">
                Could not load your trips: {myTripsError}{' '}
                <button className="btn-secondary" onClick={() => {
                  setMyTrips(null);
                  setMyTripsError('');
                  setMyTripsReload(n => n + 1);
                }}>Retry</button>
              </p>
            ) : myTrips === null ? (
              <p className="text-muted">Loading your trips...</p>
            ) : myTrips.length === 0 ? (
              <p className="empty-state">You have no trips yet. Plan one below or join your friends with an invite code.</p>
            ) : (
              <div className="trip-cards">
                {myTrips.map(t => (
                  <div key={t.id} className="trip-card">
                    <span className="trip-card-name">{t.name}</span>
                    <span>{t.destination}</span>
                    <span className="text-muted">{tripDate.format(new Date(t.startDate.slice(0, 10)))} → {tripDate.format(new Date(t.endDate.slice(0, 10)))} · {t.role} · code {t.inviteCode}</span>
                    <button className="btn-primary" onClick={() => openMyTrip(t.id, t.participantId)}>Open</button>
                  </div>
                ))}
              </div>
            )}
          </section>

          {errorMessage && (
            <div className={`error-banner ${errorMessage.startsWith('Warning') ? 'is-warning' : ''}`} role="alert">
              {errorMessage}
            </div>
          )}

          <div className="two-col">
            <section className="card">
              <h2>Plan a new trip</h2>
              <form onSubmit={handleCreateTrip} className="form-grid">
                <label className="form-field">Trip name<input  value={createForm.name} onChange={e => setCreateForm({...createForm, name: e.target.value})} required /></label>
                <PlaceAutocomplete citiesOnly
                  apiBase={API_BASE}
                  label="Destination"
                  value={createForm.destination}
                  placeholder="Start typing a city..."
                  required
                  onValueChange={text => setCreateForm(form => ({ ...form, destination: text, destinationLatitude: null, destinationLongitude: null }))}
                  onSelect={city => setCreateForm(form => ({ ...form, destination: city.name, destinationLatitude: city.latitude, destinationLongitude: city.longitude }))}
                />
                <label className="form-field">Start date<input type="date" min={today} max="2100-12-31" value={createForm.startDate} onChange={e => setCreateForm({...createForm, startDate: e.target.value})} required /></label>
                <label className="form-field">End date<input type="date" min={createForm.startDate || today} max="2100-12-31" value={createForm.endDate} onChange={e => setCreateForm({...createForm, endDate: e.target.value})} required /></label>
                <button type="submit" className="btn-primary" disabled={loading}>{loading ? 'Creating...' : 'Create trip'}</button>
              </form>
            </section>

            <section className="card">
              <h2>Join your friends</h2>
              <form onSubmit={handleJoinTrip} className="form-grid">
                <label className="form-field">Invite code (6 characters)<input  value={joinForm.inviteCode} onChange={e => setJoinForm({...joinForm, inviteCode: e.target.value})} required /></label>
                <button type="submit" className="btn-outline" disabled={loading}>{loading ? 'Joining...' : 'Join trip'}</button>
              </form>
            </section>
          </div>
        </main>
      </>
    );
  }

  return (
    <>
      {header}
      <main className="page">
        <section className="trip-bar">
          <div className="trip-bar-left">
            <TripMenu
              items={TAB_ITEMS}
              active={activeTab}
              onSelect={id => { setActiveTab(id); setErrorMessage(''); }}
            />
            <div className="trip-id">
              <div className="avatars" aria-hidden="true">
                {participantsList.slice(0, 4).map((p, i) => (
                  <span key={p.id} className={`avatar c${i % 4}`}>{(p.name || '?').slice(0, 1).toUpperCase()}</span>
                ))}
              </div>
              <div>
                <div className="trip-title">{currentTrip.name}</div>
                <div className="trip-meta">{currentTrip.destination} · {participantsList.length} {participantsList.length === 1 ? 'traveller' : 'travellers'}</div>
              </div>
            </div>
          </div>
          <div className="trip-bar-right">
            <span className="code-badge">CODE {currentTrip.inviteCode}</span>
            <button type="button" className="btn-primary" onClick={copyInviteCode}>{codeCopied ? 'Copied!' : 'Invite friends'}</button>
            {activeTab !== 'summary' && (
              <button type="button" className="btn-outline" onClick={() => { setActiveTab('summary'); setErrorMessage(''); }}>
                Summary & PDF
              </button>
            )}
          </div>
        </section>

        {errorMessage && <div className="error-banner" role="alert">{errorMessage}</div>}
        {scheduleError && <div className="error-banner" role="alert">Could not load the calendar. {scheduleError}</div>}

        <div className="card content-card">
        {activeTab === 'overview' && (
          <div>
            <h2>Trip overview</h2>
            {summary ? (
              <div className="stats-grid">
                <div className="stat-box">
                  <h3>Total planned budget</h3>
                  <p className="stat-value">€{totalPlanned.toFixed(2)}</p>
                </div>
                <div className="stat-box">
                  <h3>Spent so far</h3>
                  <p className="stat-value">€{totalSpent.toFixed(2)}</p>
                </div>
                <div className="stat-box">
                  <h3>Cost per person</h3>
                  <p className="stat-value">€{costPerPerson.toFixed(2)}</p>
                </div>
              </div>
            ) : <p className="text-muted">Loading authoritative budget summary from server...</p>}
            <CategoryBars results={categoryResults} />
            <BudgetAlerts results={categoryResults} expenses={expensesList} />
            <div className="stats-grid">
              <div className="stat-box">
                <h3>Coming up</h3>
                {nextEntry ? (
                  <>
                    <p className="next-up" title={nextEntry.activity.name}>{nextEntry.activity.name}</p>
                    <p className="text-muted">
                      {new Date(nextEntry.startTime).toLocaleString('en-GB', { weekday: 'long', hour: '2-digit', minute: '2-digit', hour12: false })}
                    </p>
                  </>
                ) : <p className="text-muted">{calendarStatus}</p>}
                <div className="overview-actions">
                  <button type="button" className="btn-outline" disabled={!schedule}
                          onClick={() => schedule.length ? openCalendar((nextEntry || schedule[0]).startTime) : setActiveTab('activities')}>
                    {schedule?.length ? 'See the plan' : 'Add things to do'}
                  </button>
                </div>
              </div>
              <div className="stat-box">
                <h3>Balances</h3>
                <p className="text-muted">See the fewest payments needed to settle up.</p>
                <div className="overview-actions">
                  <button type="button" className="btn-outline" onClick={() => setActiveTab('settlements')}>Open balances</button>
                </div>
              </div>
            </div>
          </div>
        )}

        {activeTab === 'participants' && (
          <div>
            <h2>People ({participantsList.length})</h2>
            <ul className="list people-list">
              {participantsList.map((p, i) => (
                <li key={p.id} className="list-item">
                  <span className="person">
                    <span className={`avatar c${i % 4}`}>{(p.name || '?').slice(0, 1).toUpperCase()}</span>
                    <span><strong>{p.name}</strong> <span className="text-muted">({p.role})</span></span>
                  </span>
                </li>
              ))}
            </ul>
            {participantsList.length <= 1 && (
              <p className="empty-state" style={{ marginTop: '20px' }}>
                Nobody else has joined this trip yet. Share the code {currentTrip.inviteCode} with your friends.
              </p>
            )}
          </div>
        )}

        {activeTab === 'categories' && (
          <div>
            <h2>Budget limits</h2>
            <form onSubmit={handleSetLimits} className="budget-limits-form">
              {Object.keys(categoryLimits).map(cat => (
                <div key={cat} className="form-field">
                  <label htmlFor={`limit-${cat}`}>{cat} (€)</label>
                  <input
                    id={`limit-${cat}`}
                    type="number"
                    min="0"
                    value={categoryLimits[cat]}
                    onChange={e => setCategoryLimits({...categoryLimits, [cat]: e.target.value})}
                  />
                </div>
              ))}
              <button type="submit" className="btn-primary" disabled={loading}>{loading ? 'Saving...' : 'Save Limits'}</button>
            </form>

            <div>
              <h3>Spending by category</h3>
              {categoryResults?.length > 0 ? (
                <CategoryBars results={categoryResults} />
              ) : (
                <p className="text-muted">{categoryResults ? 'Save limits to compare spending with your budget.' : 'Loading budget status...'}</p>
              )}
            </div>
          </div>
        )}

        {activeTab === 'expenses' && (
  <div>
    <h2>Expenses</h2>
    <BudgetAlerts results={categoryResults} expenses={expensesList} />
    <form onSubmit={handleAddExpense} className="budget-limits-form">
              <label className="form-field">Amount (€)
              <input
                type="number"
                min="0.01"
                step="any"

                value={expenseForm.amount}
                onChange={e => setExpenseForm({...expenseForm, amount: e.target.value})}
                required
              />
              </label>
              <label className="form-field">Category
              <select value={expenseForm.category} onChange={e => setExpenseForm({...expenseForm, category: e.target.value})}>
                <option value="Food">Food</option>
                <option value="Transport">Transport</option>
                <option value="Activities">Activities</option>
                <option value="Accommodation">Accommodation</option>
              </select>
              </label>
              <label className="form-field expense-payer">Paid By
              <select value={expenseForm.participantId} onChange={e => setExpenseForm({...expenseForm, participantId: e.target.value})} required>
                <option value="">Select Who Paid</option>
                {participantsList.map(p => (
                  <option key={p.id} value={p.id}>{p.name}</option>
                ))}
              </select>
              </label>
              <button type="submit" className="btn-primary" disabled={loading}>{loading ? 'Adding...' : 'Add Expense'}</button>
            </form>

            {categoryResults?.length > 0 && (
              <div style={{ marginBottom: '30px' }}>
                <h3>Spending by category</h3>
                <CategoryBars results={categoryResults} />
              </div>
            )}

            <h3>Expense History</h3>
            {expensesList.length > 0 ? (
              <ul className="list">
                {expensesList.map((exp, idx) => (
                  <li key={idx} className="list-item">
                    <span><strong>€{Number(exp.amount).toFixed(2)}</strong> ({exp.category}) paid by <em>{exp.participant?.name || 'Unknown'}</em></span>
                    <span className="text-muted">{new Date(exp.date).toLocaleDateString()}</span>
                  </li>
                ))}
              </ul>
            ) : <p className="text-muted">No expenses recorded yet.</p>}
          </div>
        )}

        {activeTab === 'activities' && (
          <div>
            <h2>Things to do</h2>
            <ActivitiesPanel
                recommendation={recommendation}
                tripId={currentTrip.id}
                participantId={activeParticipantId}
                tripStartDate={currentTrip.startDate}
                tripEndDate={currentTrip.endDate}
                onScheduleChange={refreshSchedule}
                onOpenCalendar={date => {
                  setCalendarFocus(date || currentTrip.startDate.slice(0, 10));
                  setActiveTab('calendar');
                }}
            />
          </div>
        )}

        {activeTab === 'itinerary' && (
          <div>
            <h2 className="heading-with-help">Route generator
              <HelpTip label="About route generation">Routes use all activities and ignore budget selections and scheduled times. Choose Apply to Calendar to add the full route. Existing entries are kept.</HelpTip>
            </h2>
            <form onSubmit={handleGeneratePlan} className="form-grid" style={{ marginBottom: '20px' }}>
              <PlaceAutocomplete
                apiBase={API_BASE}
                label="Starting location"
                placeholder="Search for a place or address"
                value={planForm.startLocation}
                onValueChange={startLocation => setPlanForm(f => ({ ...f, startLocation, startPlace: null }))}
                onSelect={startPlace => setPlanForm(f => ({ ...f, startLocation: startPlace.name, startPlace }))}
                required
              />
              <label className="form-field">Route Start Date and Time
                <input type="datetime-local" value={planForm.startTime}
                       min={`${currentTrip.startDate.slice(0, 10)}T00:00`}
                       max={`${currentTrip.endDate.slice(0, 10)}T23:59`}
                       onChange={e => setPlanForm({...planForm, startTime: e.target.value})} required />
              </label>
              <TravelModeSelect
                label="Travel mode"
                value={planForm.travelMode}
                onChange={travelMode => setPlanForm(form => ({ ...form, travelMode }))}
                disabled={loading}
              />
              <button type="submit" className="btn-primary" style={{ gridColumn: '1 / -1' }} disabled={loading || !planForm.startPlace}>{loading ? 'Generating...' : 'Generate Route'}</button>
            </form>

            {planResult.length > 0 && (
              <section>
                <h3>Suggested Route</h3>
                <p className="text-muted route-details">{routeDetails(planResult)}</p>
                <ul className="list">
                  {planResult.map((visit, idx) => (
                    <li key={idx} className="list-item">
                      <strong>{visit.name}</strong>
                      <span>{new Date(visit.arrivalTime).toLocaleTimeString('en-GB', {hour: '2-digit', minute:'2-digit', hour12: false})} – {new Date(visit.departureTime).toLocaleTimeString('en-GB', {hour: '2-digit', minute:'2-digit', hour12: false})}</span>
                    </li>
                  ))}
                </ul>
              </section>
            )}
            <div className="overview-actions">
              {planResult.length > 0 && (
                <>
                  <ApplyRouteButton key={planResult[0].id} tripId={currentTrip.id} visits={planResult}
                                    schedule={schedule} disabled={loading}
                                    onApplied={() => openCalendar(planResult[0].arrivalTime)} />
                  <button type="button" className="btn-secondary"
                          onClick={() => openCalendar(planResult[0].arrivalTime)}>View in Calendar</button>
                </>
              )}
              <button type="button" className="btn-secondary" onClick={() => setActiveTab('activities')}>Open Things to do</button>
            </div>
          </div>
        )}

        {activeTab === 'calendar' && (
          <div>
            <CalendarPanel
                key={currentTrip.id}
                tripId={currentTrip.id}
                startDate={currentTrip.startDate}
                endDate={currentTrip.endDate}
                focusDate={calendarFocus}
                plannedVisits={planResult}
                schedule={schedule}
                scheduleError={scheduleError}
                onScheduleChange={refreshSchedule}
            />
          </div>
        )}
        {activeTab === 'history' && (
          <HistoryPanel
            apiBase={API_BASE}
            tripId={currentTrip.id}
            changedBy={participantsList.find(p => p.id === activeParticipantId)?.name || 'Organizer'}
            onRestored={handleVersionRestored}
            getSession={() => sessionRef.current}
          />
        )}

        {activeTab === 'summary' && (
          <SummaryPanel
            apiBase={API_BASE}
            trip={currentTrip}
            summary={summary}
            schedule={schedule}
            scheduleError={scheduleError}
            expenses={expensesList}
          />
        )}

        {activeTab === 'settlements' && (
          <SettlementsPanel apiBase={API_BASE} trip={currentTrip} />
        )}

        {activeTab === 'recommendations' && (
          <RecommendationsPanel
            apiBase={API_BASE}
            trip={currentTrip}
            onAddActivity={place => setActiveTab('activities', place)}
          />
        )}

        {activeTab === 'checklist' && (
          <ChecklistPanel apiBase={API_BASE} trip={currentTrip} />
        )}
        
        </div>
      </main>
    </>
  );
}
