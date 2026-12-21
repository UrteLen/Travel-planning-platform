import test from 'node:test';
import assert from 'node:assert/strict';
import { editedStartTime, remainingVisits, routeDetails } from '../src/routeSchedule.js';

const visit = {
  activityId: 'museum', arrivalTime: '2028-05-15T10:00:37.123456',
  departureTime: '2028-05-15T11:00:37.123456', travelMode: 'Drive'
};

test('changing only travel mode preserves the exact arrival', () => {
  assert.equal(editedStartTime(visit.arrivalTime, '2028-05-15T10:00'), visit.arrivalTime);
});

test('changing minutes replaces the original seconds', () => {
  assert.equal(editedStartTime(visit.arrivalTime, '2028-05-15T10:01'), '2028-05-15T10:01');
});

test('hide the suggestion only when all visits match activity and time', () => {
  const visits = [visit, { ...visit, activityId: 'tour', arrivalTime: visit.departureTime }];
  const schedule = visits.map(v => ({ activity: { id: v.activityId }, startTime: v.arrivalTime }));
  assert.equal(remainingVisits(visits, schedule), 0);
  assert.equal(remainingVisits(visits, schedule.slice(1)), 1);
  schedule[0].startTime = visit.departureTime;
  assert.equal(remainingVisits(visits, schedule), 1);
});

test('show the saved mode and local date without guessing a legacy mode', () => {
  assert.equal(routeDetails([visit]), '15 May 2028 · Driving');
  assert.equal(routeDetails([{ ...visit, travelMode: null }]), '15 May 2028');
});

test('overnight routes include both dates', () => {
  const details = routeDetails([{ ...visit, departureTime: '2028-05-16T00:30:00' }]);
  assert.match(details, /15.*16 May 2028/);
});
