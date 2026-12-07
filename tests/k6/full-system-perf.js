import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate, Trend } from 'k6/metrics';

const BASE_URL = __ENV.BASE_URL || 'http://localhost:5194';

// Métricas por módulo (p50, p90, p95, p99, avg, max)
export const healthMs = new Trend('m01_health_ms', true);
export const catalogToursMs = new Trend('m02_catalog_tours_ms', true);
export const catalogPackagesMs = new Trend('m03_catalog_packages_ms', true);
export const catalogDetailMs = new Trend('m04_catalog_detail_ms', true);
export const hotelsListMs = new Trend('m05_hotels_list_ms', true);
export const hotelsDetailMs = new Trend('m06_hotels_detail_ms', true);
export const lodgingDepMs = new Trend('m07_departure_lodging_ms', true);
export const mobilityMs = new Trend('m08_mobility_ms', true);
export const profileMs = new Trend('m09_client_profile_ms', true);
export const resListMs = new Trend('m10_client_res_list_ms', true);
export const resDetailMs = new Trend('m11_client_res_detail_ms', true);
export const adminResMs = new Trend('m12_admin_reservations_ms', true);
export const adminClientsMs = new Trend('m13_admin_clients_ms', true);
export const adminHotelsMs = new Trend('m14_admin_hotels_ms', true);
export const adminMobilityMs = new Trend('m15_admin_mobility_ms', true);
export const adminAuditMs = new Trend('m16_admin_audit_ms', true);
export const authLoginMs = new Trend('m17_auth_login_ms', true);
export const resCreateMs = new Trend('m18_res_create_ms', true);
export const resCancelMs = new Trend('m19_res_cancel_ms', true);

export const serverErrors = new Rate('http_5xx_errors');
export const createdCount = new Counter('reservations_created_201');
export const conflictCount = new Counter('reservations_conflict_409');
export const unexpectedCount = new Counter('unexpected_status_count');

export const options = {
  summaryTrendStats: ['avg', 'min', 'med', 'p(90)', 'p(95)', 'p(99)', 'max'],
  scenarios: {
    s1_public_reads: {
      executor: 'constant-vus',
      vus: 30,
      duration: '12s',
      startTime: '0s',
      exec: 'publicReads',
    },
    s2_client_reads: {
      executor: 'constant-vus',
      vus: 20,
      duration: '12s',
      startTime: '13s',
      exec: 'clientReads',
    },
    s3_admin_reads: {
      executor: 'constant-vus',
      vus: 15,
      duration: '10s',
      startTime: '26s',
      exec: 'adminReads',
    },
    s4_auth_login: {
      executor: 'per-vu-iterations',
      vus: 5,
      iterations: 3,
      startTime: '37s',
      exec: 'authLogin',
    },
    s5_reservation_concurrency: {
      executor: 'per-vu-iterations',
      vus: 25,
      iterations: 1,
      startTime: '42s',
      exec: 'reservationConcurrency',
    },
  },
  thresholds: {
    http_5xx_errors: ['rate==0'],
    unexpected_status_count: ['count==0'],
    m01_health_ms: ['p(95)<300'],
    m02_catalog_tours_ms: ['p(95)<300'],
    m03_catalog_packages_ms: ['p(95)<300'],
    m04_catalog_detail_ms: ['p(95)<300'],
    m05_hotels_list_ms: ['p(95)<300'],
    m06_hotels_detail_ms: ['p(95)<300'],
    m07_departure_lodging_ms: ['p(95)<300'],
    m08_mobility_ms: ['p(95)<300'],
    m09_client_profile_ms: ['p(95)<300'],
    m10_client_res_list_ms: ['p(95)<300'],
    m11_client_res_detail_ms: ['p(95)<300'],
    m12_admin_reservations_ms: ['p(95)<300'],
    m13_admin_clients_ms: ['p(95)<300'],
    m14_admin_hotels_ms: ['p(95)<300'],
    m15_admin_mobility_ms: ['p(95)<300'],
    m16_admin_audit_ms: ['p(95)<300'],
  },
};

function record(res, trend, expected = 200) {
  trend.add(res.timings.duration);
  serverErrors.add(res.status >= 500);
  if (res.status !== expected) {
    unexpectedCount.add(1);
  }
  check(res, { [`HTTP ${expected}`]: (r) => r.status === expected });
}

export function setup() {
  const ts = Date.now();
  const jsonHeaders = { headers: { 'Content-Type': 'application/json' } };

  // 1) Registrar y verificar cliente temporal
  const clientEmail = `k6-full-${ts}@example.test`;
  const clientPassword = 'Clave-ficticia-123';
  const reg = http.post(
    `${BASE_URL}/api/v1/auth/register`,
    JSON.stringify({ email: clientEmail, password: clientPassword, fullName: 'Cliente Full Perf', phone: null }),
    jsonHeaders
  );
  if (reg.status !== 201) throw new Error(`Register failed: ${reg.status} ${reg.body}`);

  const tokRes = http.get(`${BASE_URL}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(clientEmail)}`);
  const verificationToken = tokRes.json('token');
  const ver = http.post(`${BASE_URL}/api/v1/auth/verify-email`, JSON.stringify({ token: verificationToken }), jsonHeaders);
  if (ver.status !== 200) throw new Error(`Verify failed: ${ver.status} ${ver.body}`);

  const clientLogin = http.post(`${BASE_URL}/api/v1/auth/login`, JSON.stringify({ email: clientEmail, password: clientPassword }), jsonHeaders);
  if (clientLogin.status !== 200) throw new Error(`Client login failed: ${clientLogin.status}`);
  const clientToken = clientLogin.json('accessToken');

  // 2) Login Admin demo
  const adminLogin = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email: 'admin@dmgotravel.com', password: 'Admin-DMGo-2026!' }),
    jsonHeaders
  );
  if (adminLogin.status !== 200) throw new Error(`Admin login failed: ${adminLogin.status} ${adminLogin.body}`);
  const adminToken = adminLogin.json('accessToken');

  // 3) Obtener tour + departure disponible y hotel público
  const tours = http.get(`${BASE_URL}/api/v1/catalog/tours?page=1&pageSize=10`).json('items') || [];
  let tourId = null;
  let departureId = null;
  for (const t of tours) {
    const det = http.get(`${BASE_URL}/api/v1/catalog/tours/${t.id}`).json();
    const deps = det.departures || [];
    for (const d of deps) {
      if ((d.availableSpots ?? d.capacity ?? 0) > 0) {
        tourId = t.id;
        departureId = d.id;
        break;
      }
    }
    if (departureId) break;
  }
  if (!departureId) throw new Error('No departure disponible');

  const hotelsBody = http.get(`${BASE_URL}/api/v1/hotels`).json();
  const hotelsList = Array.isArray(hotelsBody) ? hotelsBody : (hotelsBody.items || []);
  const hotelId = hotelsList.length > 0 ? hotelsList[0].id : null;
  if (!hotelId) throw new Error('No hotel público disponible');

  // 4) Crear reserva base para GET /reservations/{id}
  const sampleRes = http.post(
    `${BASE_URL}/api/v1/reservations`,
    JSON.stringify({ departureId, travelers: 1 }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${clientToken}`,
        'Idempotency-Key': `k6-full-setup-${ts}`,
      },
    }
  );
  if (sampleRes.status !== 201) throw new Error(`Sample reservation failed: ${sampleRes.status} ${sampleRes.body}`);

  return {
    ts,
    clientEmail,
    clientPassword,
    clientToken,
    adminToken,
    tourId,
    departureId,
    hotelId,
    sampleReservationId: sampleRes.json('id'),
    sampleReservationVersion: sampleRes.json('version'),
  };
}

export function publicReads(data) {
  record(http.get(`${BASE_URL}/health`), healthMs);
  record(http.get(`${BASE_URL}/api/v1/catalog/tours?page=1&pageSize=10`), catalogToursMs);
  record(http.get(`${BASE_URL}/api/v1/catalog/packages?page=1&pageSize=10`), catalogPackagesMs);
  record(http.get(`${BASE_URL}/api/v1/catalog/tours/${data.tourId}`), catalogDetailMs);
  record(http.get(`${BASE_URL}/api/v1/hotels`), hotelsListMs);
  record(http.get(`${BASE_URL}/api/v1/hotels/${data.hotelId}`), hotelsDetailMs);
  record(http.get(`${BASE_URL}/api/v1/departures/${data.departureId}/lodging`), lodgingDepMs);
  record(http.get(`${BASE_URL}/api/v1/mobility`), mobilityMs);
}

export function clientReads(data) {
  const h = { headers: { Authorization: `Bearer ${data.clientToken}` } };
  record(http.get(`${BASE_URL}/api/v1/profile`, h), profileMs);
  record(http.get(`${BASE_URL}/api/v1/reservations?page=1&pageSize=10`, h), resListMs);
  record(http.get(`${BASE_URL}/api/v1/reservations/${data.sampleReservationId}`, h), resDetailMs);
}

export function adminReads(data) {
  const h = { headers: { Authorization: `Bearer ${data.adminToken}` } };
  record(http.get(`${BASE_URL}/api/v1/admin/reservations?page=1&pageSize=10`, h), adminResMs);
  record(http.get(`${BASE_URL}/api/v1/admin/clients?page=1&pageSize=10`, h), adminClientsMs);
  record(http.get(`${BASE_URL}/api/v1/admin/hotels?page=1&pageSize=10`, h), adminHotelsMs);
  record(http.get(`${BASE_URL}/api/v1/admin/mobility?page=1&pageSize=10`, h), adminMobilityMs);
  record(http.get(`${BASE_URL}/api/v1/admin/audit?page=1&pageSize=10`, h), adminAuditMs);
}

export function authLogin(data) {
  const res = http.post(
    `${BASE_URL}/api/v1/auth/login`,
    JSON.stringify({ email: data.clientEmail, password: data.clientPassword }),
    { headers: { 'Content-Type': 'application/json' } }
  );
  record(res, authLoginMs, 200);
}

export function reservationConcurrency(data) {
  const key = `k6-full-conc-${data.ts}-vu${__VU}`;
  const res = http.post(
    `${BASE_URL}/api/v1/reservations`,
    JSON.stringify({ departureId: data.departureId, travelers: 1 }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${data.clientToken}`,
        'Idempotency-Key': key,
      },
    }
  );
  resCreateMs.add(res.timings.duration);
  serverErrors.add(res.status >= 500);

  if (res.status === 201) {
    createdCount.add(1);
    const id = res.json('id');
    const version = res.json('version');
    sleep(2);
    const cancelRes = http.post(
      `${BASE_URL}/api/v1/reservations/${id}/cancel`,
      JSON.stringify({ version }),
      {
        headers: {
          'Content-Type': 'application/json',
          Authorization: `Bearer ${data.clientToken}`,
          'Idempotency-Key': `${key}-cancel`,
        },
      }
    );
    resCancelMs.add(cancelRes.timings.duration);
    serverErrors.add(cancelRes.status >= 500);
    if (cancelRes.status !== 200) unexpectedCount.add(1);
  } else if (res.status === 409) {
    conflictCount.add(1);
  } else {
    unexpectedCount.add(1);
  }

  check(res, {
    'POST /reservations 201 o 409': (r) => r.status === 201 || r.status === 409,
    'sin error 5xx': (r) => r.status < 500,
  });
}

export function teardown(data) {
  http.post(
    `${BASE_URL}/api/v1/reservations/${data.sampleReservationId}/cancel`,
    JSON.stringify({ version: data.sampleReservationVersion }),
    {
      headers: {
        'Content-Type': 'application/json',
        Authorization: `Bearer ${data.clientToken}`,
        'Idempotency-Key': `k6-full-teardown-${data.ts}`,
      },
    }
  );
}
