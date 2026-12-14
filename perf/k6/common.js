import http from 'k6/http';
import { check } from 'k6';
import { Counter } from 'k6/metrics';

http.setResponseCallback(http.expectedStatuses(200, 201, 202, 409));
export const requestSuccess = new Counter('request_success');
export const readSuccess = new Counter('read_success');
export const reservationSuccess = new Counter('reservation_success');
export const replaySuccess = new Counter('replay_success');
export const expectedConflict = new Counter('expected_conflict');
export const unexpectedError = new Counter('unexpected_error');
export const base = (__ENV.BASE_URL || '').replace(/\/$/, '');
export const screening = __ENV.SCREENING_ID || '';
export const actorPrefix = __ENV.ACTOR_PREFIX || 'k6';
export function required(name, value) {
  if (!value) throw new Error(`Set ${name}; scenarios require pre-seeded isolated data.`);
}
export function request(method, path, body, headers = {}) {
  const response = http.request(method, `${base}${path}`, body ? JSON.stringify(body) : null,
    { headers: { 'Content-Type': 'application/json', ...headers }, timeout: __ENV.REQUEST_TIMEOUT || '5s' });
  return response;
}
export function classify(response, successStatuses, conflictStatuses = [], kind = 'request') {
  if (successStatuses.includes(response.status)) {
    requestSuccess.add(1);
    if (kind === 'read') readSuccess.add(1);
    if (kind === 'reservation') reservationSuccess.add(1);
    if (kind === 'replay') replaySuccess.add(1);
  }
  else if (conflictStatuses.includes(response.status)) expectedConflict.add(1);
  else unexpectedError.add(1);
  check(response, { 'status classified': r => successStatuses.includes(r.status) || conflictStatuses.includes(r.status) });
  return response;
}
export function options(tag, scenarioOverrides = {}) {
  const scenario = { executor: 'constant-vus', vus: Number(__ENV.VUS || 5), duration: __ENV.DURATION || '1m', ...scenarioOverrides };
  if (scenario.executor !== 'constant-vus') delete scenario.duration;
  return { scenarios: { [tag]: scenario },
    thresholds: { http_req_failed: ['rate<0.02'], http_req_duration: ['p(95)<1000'], unexpected_error: ['count==0'] } };
}
export function actor() { return `${actorPrefix}-${__VU}-${__ITER}`; }
export function reservation(seatIds, idempotencyKey = `k6-${__VU}-${__ITER}`) {
  return request('POST', `/api/v1/booking/screenings/${screening}/reservations`, { seatIds },
    { 'X-Actor-Id': actor(), 'Idempotency-Key': idempotencyKey });
}
