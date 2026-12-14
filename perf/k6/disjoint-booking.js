import { options as makeOptions, required, base, screening, classify, reservation } from './common.js';
const iterations = Number(__ENV.DISJOINT_ITERATIONS || 10);
const vus = Number(__ENV.VUS || 5);
export const options = makeOptions('disjoint_booking', { executor: 'per-vu-iterations', iterations, maxDuration: '5m' });
const seats = (__ENV.SEAT_IDS || '').split(',').filter(Boolean);
export default function () {
  required('BASE_URL', base); required('SCREENING_ID', screening);
  required('DISJOINT_ITERATIONS is an integer from 1 through 20', Number.isInteger(iterations) && iterations >= 1 && iterations <= 20);
  required(`SEAT_IDS (at least VUS * DISJOINT_ITERATIONS = ${vus * iterations})`, seats.length >= vus * iterations);
  const seat = seats[(__VU - 1) * iterations + __ITER];
  classify(reservation([seat]), [201], [], 'reservation');
}
