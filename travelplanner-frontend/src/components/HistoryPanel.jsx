import { useCallback, useEffect, useState } from 'react';
import ConfirmDialog from './ConfirmDialog';
import { readError } from '../apiError';

export default function HistoryPanel({ apiBase, tripId, changedBy, onRestored, getSession }) {
  const [history, setHistory] = useState([]);
  const [loading, setLoading] = useState(true);
  const [pendingRestore, setPendingRestore] = useState(null);
  const [busyVersion, setBusyVersion] = useState(null);
  const [message, setMessage] = useState('');

  const load = useCallback(async () => {
    try {
      const res = await fetch(`${apiBase}/plan/${tripId}/history`);
      if (!res.ok) throw new Error(await readError(res));
      setHistory(await res.json());
      setMessage('');
    } catch (err) {
      setMessage(err.message);
    } finally {
      setLoading(false);
    }
  }, [apiBase, tripId]);

  useEffect(() => {
    let cancelled = false;
    Promise.resolve().then(() => {
      if (!cancelled) load();
    });
    return () => { cancelled = true; };
  }, [load]);

  async function restore(versionNumber) {
    setPendingRestore(null);
    const session = getSession ? getSession() : undefined;
    setBusyVersion(versionNumber);
    try {
      const res = await fetch(
        `${apiBase}/plan/${tripId}/restore/${versionNumber}?changedBy=${encodeURIComponent(changedBy)}`,
        { method: 'POST' }
      );
      if (!res.ok) throw new Error(await readError(res));
      if (onRestored) await onRestored(session);
      await load();
    } catch (err) {
      setMessage(err.message);
    } finally {
      setBusyVersion(null);
    }
  }

  const rows = [...history].sort((a, b) => b.versionNumber - a.versionNumber);

  return (
    <div>
      {pendingRestore !== null && (
        <ConfirmDialog fromPointer={pendingRestore.fromPointer}
                       title="Restore version?" confirmLabel="Restore version"
                       onCancel={() => setPendingRestore(null)}
                       onConfirm={() => restore(pendingRestore.versionNumber)}>
          Restore version {pendingRestore.versionNumber}? This creates a new version and keeps all previous versions. The calendar won’t be restored. Removing an activity also removes its calendar entries.
        </ConfirmDialog>
      )}
      <h2>Version history</h2>
      <p className="text-muted">
        A version is saved whenever a plan is generated, an expense is added or category limits are saved.
        Restoring a version brings back its budget, suggested route and activity list. It does not restore your calendar.
      </p>

      {message && <p className="panel-error">{message}</p>}

      {loading ? (
        <p className="text-muted">Loading history...</p>
      ) : rows.length === 0 ? (
        <p className="text-muted">No versions yet.</p>
      ) : (
        <div className="version-list">
          {rows.map((v, index) => (
            <div key={v.versionNumber} className={`version-card ${index === 0 ? 'current' : ''}`}>
              <div className="version-info">
                <div className="version-title">
                  Version {v.versionNumber}
                  {index === 0 && <span className="version-now">Now</span>}
                </div>
                <div className="version-meta">
                  <strong>{v.changedBy}</strong>
                     {v.description
                    ? ` · ${v.description}`
                    : (v.restoredFromVersion ? ` · Restored from v${v.restoredFromVersion}` : '')}
                  {` · ${new Date(v.timestamp).toLocaleString()}`}
                </div>
              </div>
              {index !== 0 && (
                <button
                  type="button"
                  className="btn-outline"
                  disabled={busyVersion !== null}
                  onClick={event => setPendingRestore({ versionNumber: v.versionNumber, fromPointer: event.detail > 0 })}
                >
                  {busyVersion === v.versionNumber ? 'Restoring...' : 'Restore version'}
                </button>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
