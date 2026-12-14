import { options as makeOptions, required, base, screening, request, classify, reservation } from './common.js';
const seats = (__ENV.SEAT_IDS || '').split(',').filter(Boolean);
const iterations = Number(__ENV.MIXED_ITERATIONS || 10);
export const options = makeOptions('mixed_read_write', { executor: 'per-vu-iterations', iterations, maxDuration: '5m' });
let writeIndex = 0;
export default function () {
  required('BASE_URL', base); required('SCREENING_ID', screening);
  required('MIXED_ITERATIONS is an integer from 1 through 20', Number.isInteger(iterations) && iterations >= 1 && iterations <= 20);
  required(`SEAT_IDS (at least VUS * MIXED_ITERATIONS = ${Number(__ENV.VUS || 5) * iterations})`, seats.length >= Number(__ENV.VUS || 5) * iterations);
  if (((__ITER + __VU) % 4) !== 0) classify(request('GET', `/api/v1/booking/screenings/${screening}/availability`), [200], [], 'read');
  else {
    const seat = seats[(__VU - 1) * iterations + writeIndex++];
    classify(reservation([seat]), [201], [], 'reservation');
  }
}
