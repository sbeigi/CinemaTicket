import { options as makeOptions, required, base, screening, classify, reservation } from './common.js';
export const options = makeOptions('hot_seat_contention');
export default function () {
  required('BASE_URL', base); required('SCREENING_ID', screening); required('HOT_SEAT_ID', __ENV.HOT_SEAT_ID);
  classify(reservation([__ENV.HOT_SEAT_ID]), [201], [409], 'reservation');
}
