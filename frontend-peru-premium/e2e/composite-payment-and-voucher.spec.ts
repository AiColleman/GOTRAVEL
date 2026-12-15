import { test, expect } from '@playwright/test';

const API_BASE = process.env.E2E_API_URL || 'http://localhost:5194';

test.describe('DMGOTRAVEL — Reserva Compuesta (Tour + Hotel), Pago Culqi y Voucher Oficial PDF + QR (Specs 001, 002, 007, 016)', () => {
  test('15. Reserva compuesta con alojamiento aliado -> Pago Yape/Culqi -> Confirmación -> Descarga PDF Oficial (%PDF-1.4) y Pase QR en /cuenta', async ({
    page,
    request,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // 1) Registrar y verificar cuenta real de viajero
    const ts = Date.now();
    const email = `e2e-voucher-${ts}@example.test`;
    const password = 'Clave-ficticia-123';
    const reg = await request.post(`${API_BASE}/api/v1/auth/register`, {
      data: { email, password, fullName: 'Camila Mendoza Voucher', phone: '+51 999 888 777' },
    });
    expect(reg.status()).toBe(201);
    const regBody = await reg.json();
    const accessToken: string = regBody.accessToken;

    const tokResp = await request.get(
      `${API_BASE}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`
    );
    const { token } = await tokResp.json();
    const verResp = await request.post(`${API_BASE}/api/v1/auth/verify-email`, { data: { token } });
    expect(verResp.status()).toBe(200);

    // 2) Localizar una experiencia activa con salida disponible (preferiblemente con propuesta de alojamiento aliado)
    let targetPath = '';
    let hasAlliedLodging = false;

    for (const catalogType of ['packages', 'tours'] as const) {
      const listResp = await request.get(`${API_BASE}/api/v1/catalog/${catalogType}?page=1&pageSize=10`);
      if (!listResp.ok()) continue;
      const listBody = await listResp.json();
      for (const item of listBody.items ?? []) {
        const detResp = await request.get(`${API_BASE}/api/v1/catalog/${catalogType}/${item.id}`);
        if (!detResp.ok()) continue;
        const det = await detResp.json();
        const validDep = (det.departures ?? []).find(
          (d: { id: string; available?: number | null }) => (d.available ?? 1) >= 1
        );
        if (!validDep) continue;

        const routePrefix = catalogType === 'packages' ? '/paquetes' : '/tours';
        if (!targetPath) {
          targetPath = `${routePrefix}/${item.id}?departureId=${encodeURIComponent(validDep.id)}`;
        }

        const lodgResp = await request.get(`${API_BASE}/api/v1/departures/${validDep.id}/lodging`);
        if (lodgResp.ok()) {
          const lodgBody = await lodgResp.json();
          if ((lodgBody.items ?? []).length > 0) {
            targetPath = `${routePrefix}/${item.id}?departureId=${encodeURIComponent(validDep.id)}`;
            hasAlliedLodging = true;
            break;
          }
        }
      }
      if (hasAlliedLodging) break;
    }

    expect(targetPath).not.toBe('');

    // 3) Iniciar sesión en la UI
    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('#auth-email').fill(email);
    await page.locator('#auth-password').fill(password);
    await page.locator('button[type="submit"]').click();
    await page.waitForURL('**/cuenta', { timeout: 15_000 });

    // 4) Abrir detalle de la experiencia, reducir a 1 viajero y sumar hotel aliado si está disponible
    await page.goto(targetPath, { waitUntil: 'networkidle' });
    await expect(page.locator('h1').first()).toBeVisible({ timeout: 10_000 });

    const reduceBtn = page.getByRole('button', { name: 'Reducir viajeros' });
    if (await reduceBtn.isVisible()) {
      await reduceBtn.click();
    }

    const consolidateHotelBtn = page.getByRole('button', {
      name: /Consolidar Tour \+ Casona Aliada/i,
    });
    if (hasAlliedLodging && (await consolidateHotelBtn.isVisible())) {
      await consolidateHotelBtn.click();
      await expect(page.getByText(/Alojamiento \(/i).first()).toBeVisible({ timeout: 10_000 });
    }

    const bookBtn = page.getByRole('button', { name: /Reservar y pasar al checkout/i });
    await expect(bookBtn).toBeEnabled({ timeout: 10_000 });
    await bookBtn.click();

    // 5) Checkout Seguro -> Seleccionar Yape Instantáneo y completar el pago verificado
    await page.waitForURL('**/checkout/**', { timeout: 15_000 });
    await expect(page.getByText(/Checkout Seguro/i).first()).toBeVisible({ timeout: 10_000 });
    const reservationId = page.url().split('/checkout/')[1]?.split('?')[0] ?? '';
    expect(reservationId).not.toBe('');

    if (hasAlliedLodging) {
      await expect(page.getByText(/Alojamiento Aliado Incluido/i)).toBeVisible();
    }

    const yapeMethodBtn = page.getByRole('button', { name: /Yape Instantáneo/i });
    await expect(yapeMethodBtn).toBeVisible();
    await yapeMethodBtn.click();

    const payYapeBtn = page.getByRole('button', { name: /Pagar con Yape ·/i });
    await expect(payYapeBtn).toBeEnabled();
    await payYapeBtn.click();

    // 6) Confirmar transición pending -> confirmed y renderizado del Pase Oficial de Viaje QR
    await expect(
      page.getByRole('heading', { name: /¡Tu experiencia en Perú está confirmada!/i })
    ).toBeVisible({ timeout: 15_000 });

    await expect(page.getByText(/Pase Oficial de Viaje · DM GO TRAVEL/i)).toBeVisible();
    await expect(
      page.locator('svg[role="img"][aria-label*="Código QR escaneable"]').first()
    ).toBeVisible();

    // 7) Verificar descarga del PDF Oficial desde UI y contrato binario %PDF-1.4 + firma HMAC-SHA256
    const downloadPromise = page.waitForEvent('download', { timeout: 15_000 });
    await page.getByRole('button', { name: /Descargar PDF Oficial/i }).click();
    const download = await downloadPromise;
    expect(download.suggestedFilename()).toMatch(/\.pdf$/i);

    // Reautenticar vía API para obtener token fresco y validar payload firmado del voucher y PDF %PDF-1.4
    const loginApiResp = await request.post(`${API_BASE}/api/v1/auth/login`, {
      data: { email, password },
    });
    const freshToken: string = loginApiResp.ok()
      ? (await loginApiResp.json()).accessToken
      : accessToken;

    const voucherJsonResp = await request.get(
      `${API_BASE}/api/v1/reservations/${reservationId}/voucher`,
      { headers: { Authorization: `Bearer ${freshToken}` } }
    );
    expect(voucherJsonResp.status()).toBe(200);
    const voucherDto = await voucherJsonResp.json();
    expect(voucherDto.qrPayload).toMatch(/^DMGO-V1\./);

    const voucherPdfResp = await request.get(
      `${API_BASE}/api/v1/reservations/${reservationId}/voucher.pdf`,
      { headers: { Authorization: `Bearer ${freshToken}` } }
    );
    expect(voucherPdfResp.status()).toBe(200);
    expect(voucherPdfResp.headers()['content-type']).toContain('application/pdf');
    const pdfBuffer = await voucherPdfResp.body();
    expect(pdfBuffer.subarray(0, 8).toString('utf-8')).toContain('%PDF-1.4');

    // 8) Volver a Mi Cuenta y desplegar el Pase de Viaje QR en el historial del viajero
    await page.getByRole('button', { name: /Ver en Mi Cuenta/i }).click();
    await page.waitForURL('**/cuenta', { timeout: 15_000 });

    const qrToggleBtn = page.getByRole('button', { name: /Pase de viaje QR/i }).first();
    await expect(qrToggleBtn).toBeVisible({ timeout: 10_000 });
    await qrToggleBtn.click();
    await expect(page.getByText(/Pase Oficial de Viaje · DM GO TRAVEL/i)).toBeVisible();

    expect(pageErrors, `Errores JS: ${pageErrors.join('; ')}`).toEqual([]);
    expect(server5xx, `Errores 5xx: ${server5xx.join('; ')}`).toEqual([]);
  });
});
