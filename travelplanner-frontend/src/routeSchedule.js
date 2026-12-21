export const travelModes = { Walk: 'Walking', Drive: 'Driving', Transit: 'Public transport' };

export function remainingVisits(visits, schedule) {
  return visits.filter(visit => !schedule?.some(entry =>
    entry.sourceVisitId === visit.id || (entry.activity.id === visit.activityId && entry.startTime === visit.arrivalTime))).length;
}

// datetime-local displays minutes, but generated arrivals can include fractional seconds.
export function editedStartTime(original, input) {
  return original?.slice(0, 16) === input ? original : input;
}

export const tripDate = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric', timeZone: 'UTC' });

export function routeDetails(visits) {
  const first = visits[0];
  const start = first.arrivalTime.slice(0, 10);
  const end = visits.at(-1).departureTime.slice(0, 10);
  const dates = start === end ? tripDate.format(new Date(start))
    : tripDate.formatRange(new Date(start), new Date(end));
  return [dates, travelModes[first.travelMode]].filter(Boolean).join(' · ');
}
