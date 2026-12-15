import { test, expect } from '@playwright/test';

const API_BASE = process.env.E2E_API_URL || 'http://localhost:5194';

test.describe('DMGOTRAVEL — Observabilidad Redis/RabbitMQ, Verificador QR HMAC-SHA256, Trending ZSET y Rate Limiting (Specs 014 & 016)', () => {
  test('16. Consola /admin/infraestructura en vivo: salud PostgreSQL/Redis/RabbitMQ, Purga O(1) de caché, Replay DLQ, Verificador QR real y Auditoría', async ({
    page,
    request,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // 1) Preparar una reserva confirmada real vía API para obtener un token QR firmado DMGO-V1 auténtico
    const ts = Date.now();
    const email = `e2e-qr-admin-${ts}@example.test`;
    const password = 'Clave-ficticia-123';
    const reg = await request.post(`${API_BASE}/api/v1/auth/register`, {
      data: { email, password, fullName: 'Mateo Quispe Embarque', phone: null },
    });
    expect(reg.status()).toBe(201);

    const tokResp = await request.get(
      `${API_BASE}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`
    );
    const { token } = await tokResp.json();
    await request.post(`${API_BASE}/api/v1/auth/verify-email`, { data: { token } });

    const loginResp = await request.post(`${API_BASE}/api/v1/auth/login`, {
      data: { email, password },
    });
    const travelerJwt: string = (await loginResp.json()).accessToken;

    const toursResp = await request.get(`${API_BASE}/api/v1/catalog/tours?page=1&pageSize=5`);
    const toursBody = await toursResp.json();
    let departureId = '';
    for (const tour of toursBody.items ?? []) {
      const detResp = await request.get(`${API_BASE}/api/v1/catalog/tours/${tour.id}`);
      const det = await detResp.json();
      const dep = (det.departures ?? []).find(
        (d: { id: string; available?: number | null }) => (d.available ?? 1) >= 1
      );
      if (dep) {
        departureId = dep.id;
        break;
      }
    }
    expect(departureId).not.toBe('');

    const createRes = await request.post(`${API_BASE}/api/v1/reservations`, {
      headers: {
        Authorization: `Bearer ${travelerJwt}`,
        'Idempotency-Key': `e2e-res-${ts}`,
      },
      data: {
        departureId,
        travelers: 1,
      },
    });
    expect(createRes.status()).toBe(201);
    const createdReservation = await createRes.json();

    const payRes = await request.post(
      `${API_BASE}/api/v1/reservations/${createdReservation.id}/payments`,
      {
        headers: {
          Authorization: `Bearer ${travelerJwt}`,
          'Idempotency-Key': `e2e-pay-${ts}`,
        },
        data: {
          method: 'card',
          tokenId: `tok_sandbox_card_${ts}`,
          email,
        },
      }
    );
    expect(payRes.ok()).toBeTruthy();

    const voucherResp = await request.get(
      `${API_BASE}/api/v1/reservations/${createdReservation.id}/voucher`,
      { headers: { Authorization: `Bearer ${travelerJwt}` } }
    );
    expect(voucherResp.status()).toBe(200);
    const { qrPayload } = await voucherResp.json();
    expect(qrPayload).toMatch(/^DMGO-V1\./);

    // 2) Iniciar sesión como Administrador y abrir /admin/infraestructura
    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('#auth-email').fill('admin@dmgotravel.com');
    await page.locator('#auth-password').fill('Admin-DMGo-2026!');
    await page.locator('button[type="submit"]').click();
    await page.waitForURL('**/admin/**', { timeout: 15_000 });

    const overviewPromise = page.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/admin/infrastructure/overview') &&
        res.request().method() === 'GET'
    );
    await page.goto('/admin/infraestructura', { waitUntil: 'networkidle' });
    const overviewResp = await overviewPromise;
    expect(overviewResp.status()).toBe(200);
    const initialOverview = await overviewResp.json();
    const prevCatalogEpoch: number = initialOverview.cache.epochs.catalog ?? 0;

    await expect(
      page.getByRole('heading', { name: /Infraestructura, Caché Redis & Colas RabbitMQ/i })
    ).toBeVisible();
    await expect(page.getByText(/Estado Global: Operativo/i)).toBeVisible();
    await expect(page.getByText(/dmgo\.documents\.voucher/i)).toBeVisible();
    await expect(page.getByText(/dmgo\.reservations\.reminder/i)).toBeVisible();

    // 3) Purgar caché distribuida de Catálogo y comprobar incremento O(1) del epoch en Redis
    const purgePromise = page.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/admin/infrastructure/cache/purge') &&
        res.request().method() === 'POST'
    );
    await page.getByRole('button', { name: /^Purgar Catálogo$/i }).click();
    const purgeResp = await purgePromise;
    expect(purgeResp.status()).toBe(200);
    await expect(page.getByText(`e${prevCatalogEpoch + 1}`).first()).toBeVisible({
      timeout: 10_000,
    });

    // 4) Ejecutar Replay DLQ sobre una de las tuberías AMQP durables
    const replayPromise = page.waitForResponse(
      (res) =>
        res.url().includes('/api/v1/admin/infrastructure/queues/') &&
        res.url().includes('/replay-dlq') &&
        res.request().method() === 'POST'
    );
    await page.getByRole('button', { name: /Reencolar DLQ/i }).first().click();
    const replayResp = await replayPromise;
    expect(replayResp.status()).toBe(200);

    // 5) Validar autenticidad del código QR real y luego comprobar rechazo ante manipulación de 1 carácter
    const qrInput = page.getByLabel(/Código QR firmado del voucher/i);
    await qrInput.fill(qrPayload);
    await page.getByRole('button', { name: /Validar Autenticidad QR/i }).click();

    await expect(
      page.getByText(/Firma HMAC-SHA256 Auténtica · Embarque Autorizado/i)
    ).toBeVisible({ timeout: 10_000 });
    await expect(
      page.getByText(new RegExp(`Orden #${createdReservation.reservationNumber}`, 'i'))
    ).toBeVisible();

    const lastChar = qrPayload.slice(-1);
    const tamperedQr = `${qrPayload.slice(0, -1)}${lastChar === 'A' ? 'B' : 'A'}`;
    await qrInput.fill(tamperedQr);
    await page.getByRole('button', { name: /Validar Autenticidad QR/i }).click();
    await expect(page.getByText(/Código QR Rechazado/i)).toBeVisible({ timeout: 10_000 });

    // 6) Verificar que /admin/auditoria y /admin/reservas reflejan la actividad real en PostgreSQL
    await page.goto('/admin/auditoria', { waitUntil: 'networkidle' });
    await expect(page.locator('h1, h2').first()).toBeVisible();
    await expect(page.getByText(/cachePurge|dlqReplay/i).first()).toBeVisible({ timeout: 10_000 });

    await page.goto('/admin/reservas', { waitUntil: 'networkidle' });
    await expect(page.getByText(createdReservation.reservationNumber).first()).toBeVisible({
      timeout: 10_000,
    });

    expect(pageErrors, `Errores JS: ${pageErrors.join('; ')}`).toEqual([]);
    expect(server5xx, `Errores 5xx: ${server5xx.join('; ')}`).toEqual([]);
  });

  test('17. Ranking En Tendencia (Redis ZSET), Rate Limiting RFC 7807 (HTTP 429 + Retry-After) y Contratos /health + OpenAPI 3.1', async ({
    page,
    request,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // 1) Contrato de salud /health y especificación pública OpenAPI 3.1
    const healthResp = await request.get(`${API_BASE}/health`);
    expect(healthResp.status()).toBe(200);
    const healthBody = await healthResp.json();
    expect(healthBody.status).toBe('Healthy');
    expect(healthBody.dependencies.postgres.status).toBe('Healthy');

    const openApiResp = await request.get(`${API_BASE}/openapi/v1.yaml`);
    expect(openApiResp.status()).toBe(200);
    const openApiText = await openApiResp.text();
    expect(openApiText).toContain('openapi: 3.1');

    // 2) Generar tráfico real hacia detalle de tour y hotel para alimentar el ZSET de tendencias
    await page.goto('/tours', { waitUntil: 'networkidle' });
    const firstTourHref = await page.locator('a[href^="/tours/"]').first().getAttribute('href');
    expect(firstTourHref).toBeTruthy();
    await page.goto(firstTourHref!, { waitUntil: 'networkidle' });

    await page.goto('/hoteles', { waitUntil: 'networkidle' });
    const firstHotelHref = await page.locator('a[href^="/hoteles/"]').first().getAttribute('href');
    expect(firstHotelHref).toBeTruthy();
    await page.goto(firstHotelHref!, { waitUntil: 'networkidle' });

    const trendingResp = await request.get(`${API_BASE}/api/v1/catalog/trending?limit=6`);
    expect(trendingResp.status()).toBe(200);
    const trendingBody = await trendingResp.json();
    expect((trendingBody.offers ?? []).length).toBeGreaterThan(0);

    await page.goto('/tours', { waitUntil: 'networkidle' });
    await expect(page.getByText(/Tendencia/i).first()).toBeVisible({ timeout: 10_000 });

    // 3) Rate Limiting Distribuido (RFC 7807 ProblemDetails 429 + Retry-After) con IP sintética aislada
    const syntheticIp = `198.51.100.${Math.floor(Math.random() * 200) + 20}`;
    let saw429 = false;
    for (let attempt = 1; attempt <= 9; attempt++) {
      const rlResp = await request.post(`${API_BASE}/api/v1/auth/password/forgot`, {
        headers: {
          'X-Forwarded-For': syntheticIp,
        },
        data: {
          email: `ratelimit-${attempt}@example.test`,
        },
      });

      if (rlResp.status() === 429) {
        saw429 = true;
        expect(rlResp.headers()['content-type']).toContain('application/problem+json');
        expect(rlResp.headers()['retry-after']).toBeTruthy();
        const problem = await rlResp.json();
        expect(problem.status).toBe(429);
        expect(problem.code).toBe('rate_limit_exceeded');
        break;
      }
    }
    expect(saw429, 'Se esperaba HTTP 429 Too Many Requests al superar la ventana configurada').toBe(
      true
    );

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });
});
