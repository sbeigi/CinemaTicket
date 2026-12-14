import { check } from 'k6';
import { options as makeOptions, required, base, screening, classify, request, unexpectedError, replaySuccess } from './common.js';
export const options = makeOptions('idempotency_replay');
const seats = (__ENV.SEAT_IDS || '').split(',').filter(Boolean);
export default function () {
  required('BASE_URL', base); required('SCREENING_ID', screening); required('SEAT_IDS', seats.length);
  const key = __ENV.IDEMPOTENCY_KEY || '';
  required('IDEMPOTENCY_KEY', key);
  required('EXPECTED_RESERVATION_ID', __ENV.EXPECTED_RESERVATION_ID);
  required('REPLAY_ACTOR', __ENV.REPLAY_ACTOR);
  const body = { seatIds: seats };
  const response = request('POST', `/api/v1/booking/screenings/${screening}/reservations`, body,
    { 'X-Actor-Id': __ENV.REPLAY_ACTOR, 'Idempotency-Key': key });
  classify(response, [201]);
  let id = null;
  try { id = response.json('id'); } catch (_) { /* counted as an unexpected replay result below */ }
  const sameReservation = typeof id === 'string' && id.toLowerCase() === __ENV.EXPECTED_RESERVATION_ID.toLowerCase();
  if (sameReservation) replaySuccess.add(1);
  else unexpectedError.add(1);
  check(response, { 'replay returns expected reservation id': () => sameReservation });
}
