import { useState } from 'react';
import { readError } from '../apiError';

const check = (
  <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="#F6B042" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M20 6 9 17l-5-5" /></svg>
);

function Feature({ title, text, warm, children }) {
  return (
    <div className="feature-card">
      <div className={`feature-icon ${warm ? 'warm' : ''}`}>
        <svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="#2F6DB8" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{children}</svg>
      </div>
      <h3>{title}</h3>
      <p>{text}</p>
    </div>
  );
}

export default function AuthPanel({ apiBase, onAuth }) {
  const [mode, setMode] = useState('register');
  const [form, setForm] = useState({ email: '', displayName: '', password: '' });
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);

  async function submit(e) {
    e.preventDefault();
    setError('');
    setBusy(true);
    try {
      const body = mode === 'login'
        ? { email: form.email, password: form.password }
        : form;
      const res = await fetch(`${apiBase}/auth/${mode}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
      });
      if (!res.ok) throw new Error(await readError(res));
      onAuth(await res.json());
    } catch (err) {
      setError(err.message);
    } finally {
      setBusy(false);
    }
  }

  function switchMode(next) {
    setMode(next);
    setError('');
  }

  function goToForm(next) {
    switchMode(next);
    document.getElementById('auth-card')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
  }

  return (
    <div className="landing">
      <header className="site-header">
        <div className="brand">
          <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="#fff" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d="M21 3 3 10.5l7 3 3 7z" /></svg>
          Travel Planner
        </div>
        <nav className="header-actions">
          <a href="#features">What’s inside</a>
          <button type="button" className="btn-light" onClick={() => goToForm('login')}>Log in</button>
        </nav>
      </header>

      <section className="hero">
        <svg className="hero-deco hero-route" width="520" height="220" viewBox="0 0 520 220" fill="none" aria-hidden="true">
          <path d="M10 200 C 120 40, 220 220, 320 110 S 460 30, 510 60" stroke="#fff" strokeWidth="3" strokeDasharray="2 12" strokeLinecap="round" />
          <circle cx="10" cy="200" r="8" fill="#F6B042" />
          <path d="M510 60 l-16 -22 a12 12 0 1 1 32 0 z" fill="#F6B042" />
        </svg>
        <div className="hero-deco hero-blob" />
        <div className="hero-deco hero-sun" />

        <div className="hero-copy">
          <span className="hero-badge">Trips are better with friends</span>
          <h1 className="hero-title">Plan your next trip with friends. Without the chaos.</h1>
          <p className="hero-lead">Pick places, vote on ideas, keep an eye on the budget and split the bill, all in one friendly place.</p>
          <div className="hero-actions">
            <button type="button" className="btn-amber btn-large" onClick={() => goToForm('register')}>Let’s plan a trip</button>
            <a href="#features" className="btn-outline btn-large hero-ghost">See what’s inside</a>
          </div>
          <div className="hero-checks">
            <span>{check}Join with a code</span>
            <span>{check}No awkward maths</span>
            <span>{check}A PDF recap</span>
          </div>
        </div>

        <div className="auth-card" id="auth-card">
          <h2>{mode === 'login' ? 'Welcome back' : 'Hop in, it’s free'}</h2>
          <div className="auth-tabs" role="tablist">
            <button type="button" role="tab" aria-selected={mode === 'register'} className={`auth-tab ${mode === 'register' ? 'active' : ''}`} onClick={() => switchMode('register')}>Sign up</button>
            <button type="button" role="tab" aria-selected={mode === 'login'} className={`auth-tab ${mode === 'login' ? 'active' : ''}`} onClick={() => switchMode('login')}>Log in</button>
          </div>
          {error && <div className="error-banner" role="alert">{error}</div>}
          <form onSubmit={submit} className="form-grid">
            {mode === 'register' && (
              <label className="form-field">What should we call you?
                <input value={form.displayName} placeholder="Your name" onChange={e => setForm({ ...form, displayName: e.target.value })} required />
              </label>
            )}
            <label className="form-field">Your email
              <input type="email" value={form.email} placeholder="you@example.com" onChange={e => setForm({ ...form, email: e.target.value })} required />
            </label>
            <label className="form-field">{mode === 'login' ? 'Password' : 'Pick a password (min. 8 characters)'}
              <input type="password" minLength={8} value={form.password} placeholder="At least 8 characters" onChange={e => setForm({ ...form, password: e.target.value })} required />
            </label>
            <button type="submit" className="btn-primary" disabled={busy}>
              {busy ? 'Please wait...' : mode === 'login' ? 'Log in' : 'Let’s go'}
            </button>
          </form>
        </div>
      </section>

      <section className="section" id="features">
        <h2>Made for trips with friends</h2>
        <p className="section-lead">From “where shall we go?” to “who owes what?”, we’ve got you covered.</p>
        <div className="feature-grid">
          <Feature title="Keep the budget in check" text="Set a limit for each part of the trip and we’ll nudge you before you go over.">
            <path d="M3 7h18v12H3z" /><path d="M16 13h2" /><path d="M3 7l3-3h12l3 3" />
          </Feature>
          <Feature warm title="Split bills, skip the maths" text="We work out who owes who, using the fewest payments possible.">
            <circle cx="9" cy="8" r="3" /><circle cx="17" cy="9" r="2.5" /><path d="M3 20c0-3.3 2.7-6 6-6s6 2.7 6 6" /><path d="M15.5 14.2c2.8 0 5.5 1.8 5.5 5.8" />
          </Feature>
          <Feature title="Vote on what to do" text="Throw in ideas, everyone votes, and the favourites make it into the plan.">
            <path d="M7 11v9H4v-9z" /><path d="M7 11l4-8c1.5 0 2.5 1.2 2.2 2.7L12.7 9H19a2 2 0 0 1 2 2.3l-1.2 7A2 2 0 0 1 17.8 20H7" />
          </Feature>
          <Feature warm title="A plan that really works" text="We check opening hours and travel time, so nobody ends up at a closed museum.">
            <rect x="3" y="5" width="18" height="16" rx="2" /><path d="M3 10h18M8 3v4M16 3v4" />
          </Feature>
          <Feature title="Don’t forget the charger" text="Shared packing lists with a handy progress bar.">
            <path d="M9 6h11M9 12h11M9 18h11" /><path d="m3 6 1.5 1.5L7 5M3 12l1.5 1.5L7 11M3 18l1.5 1.5L7 17" />
          </Feature>
          <Feature warm title="A neat trip recap" text="Save everything as one PDF when you’re back home.">
            <path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z" /><path d="M14 3v5h5M9 13h6M9 17h6" />
          </Feature>
        </div>
      </section>

      <section className="cta-band">
        <div>
          <h2>Where to next?</h2>
          <p>Start a trip, share the code and let your friends join in.</p>
        </div>
        <button type="button" className="btn-amber btn-large" onClick={() => goToForm('register')}>Start a trip</button>
      </section>

      <footer className="site-footer">
        <span>Travel Planner</span>
        <span>Made for friends who travel together</span>
      </footer>
    </div>
  );
}
