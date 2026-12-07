import http from 'k6/http';
import { check, sleep } from 'k6';
import { Rate, Trend } from 'k6/metrics';

// Prueba de Picos (Spike Test — AC01 + AC03):
// Simula un salto brusco de tráfico (50 -> 1,500 VUs en 5s), pico sostenido y recuperación rápida a 50 VUs.
const BASE_URL = __ENV.BASE_URL || 'http://localhost:5194';

export const serverErrors = new Rate('http_5xx_errors');
export const spikeDuration = new Trend('spike_read_ms', true);

export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
  stages: [
    { duration: '5s', target: 50 },    // Operación normal previa al pico
    { duration: '5s', target: 1500 },  // Salto brusco instantáneo (30x)
    { duration: '15s', target: 1500 }, // Sostener pico viral
    { duration: '5s', target: 50 },    // Caída brusca a tráfico normal
    { duration: '10s', target: 50 },   // Ventana de recuperación post-pico
    { duration: '5s', target: 0 },     // Cierre ordenado
  ],
  thresholds: {
    http_5xx_errors: ['rate<0.01'],
    http_req_failed: ['rate<0.05'],
  },
};

export default function () {
  const idx = __ITER % 4;
  const path =
    idx === 0
      ? '/api/v1/catalog/tours?page=1&pageSize=10'
      : idx === 1
      ? '/api/v1/catalog/packages?page=1&pageSize=10'
      : idx === 2
      ? '/api/v1/mobility'
      : '/health';

  const res = http.get(`${BASE_URL}${path}`, { tags: { endpoint: path } });
  spikeDuration.add(res.timings.duration);
  serverErrors.add(res.status >= 500);

  check(res, {
    'HTTP 200': (r) => r.status === 200,
    'sin error 5xx': (r) => r.status < 500,
  });

  sleep(0.3);
}
