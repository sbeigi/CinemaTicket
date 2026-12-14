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
const MAX_VUS = 20;
const MAX_DURATION_SECONDS = 300;
export function boundedVus() {
  const vus = Number(__ENV.VUS || 5);
  if (!Number.isInteger(vus) || vus < 1 || vus > MAX_VUS) throw new Error(`VUS must be an integer from 1 through ${MAX_VUS}`);
  return vus;
}
function boundedDuration() {
  const duration = __ENV.DURATION || '1m';
  const match = /^(\d+)(s|m)$/.exec(duration);
  if (!match) throw new Error('DURATION must use seconds or minutes, up to 5m');
  const seconds = Number(match[1]) * (match[2] === 'm' ? 60 : 1);
  if (!Number.isInteger(seconds) || seconds < 1 || seconds > MAX_DURATION_SECONDS) throw new Error('DURATION must be from 1s through 5m');
  return duration;
}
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
  const scenario = { executor: 'constant-vus', vus: boundedVus(), ...scenarioOverrides };
  if (scenario.executor === 'constant-vus') scenario.duration = boundedDuration();
  if (scenario.vus !== undefined && (!Number.isInteger(scenario.vus) || scenario.vus < 1 || scenario.vus > MAX_VUS))
    throw new Error(`VUS must be an integer from 1 through ${MAX_VUS}`);
  if (scenario.executor !== 'constant-vus') delete scenario.duration;
  return { scenarios: { [tag]: scenario },
    thresholds: {
      http_req_failed: [{ threshold: 'rate<0.02', abortOnFail: true, delayAbortEval: '30s' }],
      http_req_duration: [{ threshold: 'p(95)<1000', abortOnFail: true, delayAbortEval: '30s' }],
      unexpected_error: [{ threshold: 'count==0', abortOnFail: true, delayAbortEval: '30s' }],
    } };
}
export function actor() { return `${actorPrefix}-${__VU}-${__ITER}`; }
export function reservation(seatIds, idempotencyKey = `k6-${__VU}-${__ITER}`) {
  return request('POST', `/api/v1/booking/screenings/${screening}/reservations`, { seatIds },
    { 'X-Actor-Id': actor(), 'Idempotency-Key': idempotencyKey });
}
