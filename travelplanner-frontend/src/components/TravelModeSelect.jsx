import { travelModes } from '../routeSchedule';

export default function TravelModeSelect({ value, onChange, disabled, label = 'Travel mode to this activity' }) {
  return (
    <label className="form-field">{label}
      <select value={value} disabled={disabled} onChange={event => onChange(event.target.value)}>
        {Object.entries(travelModes).map(([mode, name]) => (
          <option key={mode} value={mode}>{name}</option>
        ))}
      </select>
    </label>
  );
}
