import { check, sleep } from 'k6';
import { Counter, Trend } from 'k6/metrics';
import { options as makeOptions, boundedVus, required, base, screening, request, classify, unexpectedError } from './common.js';

const iterations = Number(__ENV.E2E_ITERATIONS || 1);
const vus = boundedVus();
const seats = (__ENV.SEAT_IDS || '').split(',').filter(Boolean);
const actorPrefix = __ENV.ACTOR_PREFIX || 'k6-e2e';
export const options = makeOptions('payment_ticket_async', {
  executor: 'per-vu-iterations', vus, iterations, maxDuration: '10m',
});
options.thresholds.payment_booking_completion_latency = [{ threshold: 'p(95)<90000', abortOnFail: true, delayAbortEval: '30s' }];
export const asyncCompletionLatency = new Trend('payment_booking_completion_latency', true);
export const asyncCompleted = new Counter('payment_booking_completed');

function fieldIs(value, number, name) {
  return value === number || value === name;
}

export default function () {
  required('BASE_URL', base);
  required('SCREENING_ID', screening);
  required('E2E_ITERATIONS is an integer from 1 through 20', Number.isInteger(iterations) && iterations >= 1 && iterations <= 20);
  required(`SEAT_IDS (at least VUS * E2E_ITERATIONS = ${vus * iterations})`, seats.length >= vus * iterations);
  const seat = seats[(__VU - 1) * iterations + __ITER];
  const actorId = `${actorPrefix}-${__VU}-${__ITER}`;
  const key = `e2e-${__VU}-${__ITER}`;
  const started = Date.now();

  const held = classify(request('POST', `/api/v1/booking/screenings/${screening}/reservations`, { seatIds: [seat] },
    { 'X-Actor-Id': actorId, 'Idempotency-Key': key }), [201], [], 'reservation');
  if (held.status !== 201) return;
  const reservationId = held.json('id');
  if (!reservationId) { unexpectedError.add(1); return; }

  const amountMinor = Number(__ENV.AMOUNT_MINOR || 1000);
  const currency = __ENV.CURRENCY || 'USD';
  const admitted = classify(request('POST', `/api/v1/payments/reservations/${reservationId}`,
    { amountMinor, currency }, { 'X-Actor-Id': actorId }), [202]);
  if (admitted.status !== 202) return;
  const paymentId = admitted.json('id');
  if (!paymentId) { unexpectedError.add(1); return; }

  const pollTimeoutMs = Number(__ENV.POLL_TIMEOUT_MS || 60000);
  const pollMs = Number(__ENV.POLL_INTERVAL_MS || 500);
  required('POLL_TIMEOUT_MS must be an integer from 1000 through 60000', Number.isInteger(pollTimeoutMs) && pollTimeoutMs >= 1000 && pollTimeoutMs <= 60000);
  required('POLL_INTERVAL_MS must be an integer from 100 through 5000', Number.isInteger(pollMs) && pollMs >= 100 && pollMs <= 5000);
  const deadline = Date.now() + pollTimeoutMs;
  while (Date.now() < deadline) {
    const status = classify(request('GET', `/api/v1/payments/${paymentId}`, null, { 'X-Actor-Id': actorId }), [200], [], 'read');
    if (status.status !== 200) {
      unexpectedError.add(1);
      check(status, { 'payment status readable': r => r.status === 200 });
      return;
    }
    const dto = status.json();
    if (fieldIs(dto.status, 2, 'Captured') && fieldIs(dto.bookingDisposition, 1, 'Confirmed')) {
      asyncCompletionLatency.add(Date.now() - started);
      asyncCompleted.add(1);
      return;
    }
    if ([3, 4, 'Declined', 'Unavailable'].includes(dto.status) ||
        [2, 3, 4, 'Late', 'Conflicting', 'Rejected'].includes(dto.bookingDisposition)) {
      unexpectedError.add(1);
      return;
    }
    sleep(pollMs / 1000);
  }
  unexpectedError.add(1);
  check(null, { 'payment captured and Booking confirmed before timeout': () => false });
}
