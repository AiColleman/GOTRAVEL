import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate, Trend } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5194';

export const readDuration = new Trend('reservation_read_ms', true);
export const writeDuration = new Trend('reservation_create_ms', true);
export const cancelDuration = new Trend('reservation_cancel_ms', true);
export const serverErrors = new Rate('http_5xx_errors');
export const createdCount = new Counter('reservations_created_201');
export const conflictCount = new Counter('reservations_conflict_409');
export const unexpectedCount = new Counter('reservations_unexpected_status');

export const options = {
  scenarios: {
    reservations_read_ac01: {
      executor: 'constant-vus',
      vus: 30,
      duration: '15s',
      exec: 'readReservations',
    },
    reservations_concurrency_ac07: {
      executor: 'per-vu-iterations',
      vus: 25,
      iterations: 1,
      startTime: '16s',
      exec: 'concurrentCreateAndCleanup',
    },
  },
  thresholds: {
    reservation_read_ms: ['p(95)<300'],
    http_5xx_errors: ['rate==0'],
    reservations_unexpected_status: ['count==0'],
  },
};

export function setup() {
  const ts = Date.now();
  const email = `k6-perf-${ts}@example.test`;
  const password = 'Clave-ficticia-123';
  const jsonHeaders = { headers: { 'Content-Type': 'application/json' } };

  const reg = http.post(
    `${BASE_URL}/api/v1/auth/register`,
    JSON.stringify({ email, password, fullName: 'Cliente k6 Rendimiento', phone: null }),
    jsonHeaders
  );
  if (reg.status !== 201) {
    throw new Error(`Register failed: ${reg.status} ${reg.body}`);
  }

  const tokRes = http.get(`${BASE_URL}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`);
  const verificationToken = tokRes.json('token');

  const ver = http.post(
    `${BASE_URL}/api/v1/auth/verify-email`,
    JSON.stringify({ token: verificationToken }),
    jsonHeaders
  );
  if (ver.status !== 200) {
    throw new Error(`Verify failed: ${ver.status} ${ver.body}`);
  }

  const login = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email, password }),
    jsonHeaders
  );
  if (login.status !== 200) {
    throw new Error(`Login failed: ${login.status} ${login.body}`);
  }
  const accessToken = login.json('accessToken');

  // Buscar un tour con salida disponible
  const list = http.get(`${BASE_URL}/api/v1/catalog/tours?page=1&pageSize=10`);
  const items = list.json('items') || [];
  let offerId = null;
  let departureId = null;
  let initialSpots = 0;

  for (const item of items) {
    const detail = http.get(`${BASE_URL}/api/v1/catalog/tours/${item.id}`);
    const deps = detail.json('departures') || [];
    for (const d of deps) {
      const spots = d.availableSpots ?? d.capacity ?? 0;
      if (spots > 0) {
        offerId = item.id;
        departureId = d.id;
        initialSpots = spots;
        break;
      }
    }
    if (departureId) break;
  }

  if (!departureId) {
    throw new Error('No se encontró ninguna salida de tour con cupos disponibles.');
  }

  // Crear una reserva base para probar GET /api/v1/reservations/{id}
  const sampleRes = http.post(
    `${BASE_URL}/api/v1/reservations`,
    JSON.stringify({ departureId, travelers: 1 }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${accessToken}`,
        'Idempotency-Key': `k6-setup-${ts}`,
      },
    }
  );
  if (sampleRes.status !== 201) {
    throw new Error(`Sample reservation failed: ${sampleRes.status} ${sampleRes.body}`);
  }

  return {
    accessToken,
    offerId,
    departureId,
    initialSpots,
    sampleReservationId: sampleRes.json('id'),
    sampleReservationVersion: sampleRes.json('version'),
    ts,
  };
}

export function readReservations(data) {
  const authHeaders = { headers: { Authorization: `Bearer ${data.accessToken}` } };

  const listRes = http.get(`${BASE_URL}/api/v1/reservations?page=1&pageSize=10`, authHeaders);
  readDuration.add(listRes.timings.duration);
  serverErrors.add(listRes.status >= 500);
  check(listRes, { 'GET /reservations 200': (r) => r.status === 200 });

  const detailRes = http.get(`${BASE_URL}/api/v1/reservations/${data.sampleReservationId}`, authHeaders);
  readDuration.add(detailRes.timings.duration);
  serverErrors.add(detailRes.status >= 500);
  check(detailRes, { 'GET /reservations/{id} 200': (r) => r.status === 200 });
}

export function concurrentCreateAndCleanup(data) {
  const key = `k6-conc-${data.ts}-vu${__VU}`;
  const res = http.post(
    `${BASE_URL}/api/v1/reservations`,
    JSON.stringify({ departureId: data.departureId, travelers: 1 }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${data.accessToken}`,
        'Idempotency-Key': key,
      },
    }
  );

  writeDuration.add(res.timings.duration);
  serverErrors.add(res.status >= 500);

  if (res.status === 201) {
    createdCount.add(1);
    const id = res.json('id');
    const version = res.json('version');
    // Esperar a que termine el pico concurrente antes de liberar el cupo
    sleep(2);
    const cancelRes = http.post(
      `${BASE_URL}/api/v1/reservations/${id}/cancel`,
      JSON.stringify({ version }),
      {
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${data.accessToken}`,
          'Idempotency-Key': `${key}-cancel`,
        },
      }
    );
    cancelDuration.add(cancelRes.timings.duration);
    serverErrors.add(cancelRes.status >= 500);
  } else if (res.status === 409) {
    conflictCount.add(1);
  } else {
    unexpectedCount.add(1);
  }

  check(res, {
    'POST /reservations 201 o 409 controlado': (r) => r.status === 201 || r.status === 409,
    'sin error 5xx': (r) => r.status < 500,
  });
}

export function teardown(data) {
  // Cancelar la reserva base de setup para restaurar los cupos originales
  http.post(
    `${BASE_URL}/api/v1/reservations/${data.sampleReservationId}/cancel`,
    JSON.stringify({ version: data.sampleReservationVersion }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${data.accessToken}`,
        'Idempotency-Key': `k6-teardown-${data.ts}`,
      },
    }
  );
}
