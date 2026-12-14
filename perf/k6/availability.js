import { options as makeOptions, required, base, screening, request, classify } from './common.js';
export const options = makeOptions('availability');
export default function () {
  required('BASE_URL', base); required('SCREENING_ID', screening);
  classify(request('GET', `/api/v1/booking/screenings/${screening}/availability`), [200], [], 'read');
}
