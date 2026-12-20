export default function TravelModeSelect({ value, onChange, disabled, label = 'Travel mode to this activity' }) {
  return (
    <label className="form-field">{label}
      <select value={value} disabled={disabled} onChange={event => onChange(event.target.value)}>
        <option value="Walk">Walking</option>
        <option value="Drive">Driving</option>
        <option value="Transit">Public transport</option>
      </select>
    </label>
  );
}
