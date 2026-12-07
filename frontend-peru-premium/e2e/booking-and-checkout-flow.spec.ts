import { test, expect } from '@playwright/test';

const API_BASE = process.env.E2E_API_URL || 'http://localhost:5194';

test.describe('DMGOTRAVEL — Flujo Completo de Reservas, Checkout y Catálogo', () => {
  test('4. Reserva real de tour en UI -> Checkout -> Verificación en /cuenta -> Cancelación', async ({
    page,
    request,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // 1) Crear y verificar cuenta de viajero vía API
    const ts = Date.now();
    const email = `e2e-booking-${ts}@example.test`;
    const password = 'Clave-ficticia-123';
    const reg = await request.post(`${API_BASE}/api/v1/auth/register`, {
      data: { email, password, fullName: 'Viajero Reserva E2E', phone: null },
    });
    expect(reg.status()).toBe(201);

    const tokResp = await request.get(
      `${API_BASE}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`
    );
    const { token } = await tokResp.json();
    const ver = await request.post(`${API_BASE}/api/v1/auth/verify-email`, { data: { token } });
    expect(ver.status()).toBe(200);

    // 2) Iniciar sesión en la UI
    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('input[type="email"]').fill(email);
    await page.locator('input[type="password"]').fill(password);
    await page.locator('button[type="submit"]').click();
    await page.waitForURL('**/cuenta', { timeout: 15_000 });

    // 3) Navegar dentro del SPA a Tours Turísticos y abrir el primer tour disponible
    await page.getByRole('link', { name: 'Tours Turísticos' }).first().click();
    await page.waitForURL('**/tours', { timeout: 15_000 });
    const firstTourLink = page.locator('a[href^="/tours/"]').first();
    await expect(firstTourLink).toBeVisible({ timeout: 10_000 });
    await firstTourLink.click();
    await page.waitForURL('**/tours/**', { timeout: 15_000 });
    await expect(page.locator('h1').first()).toBeVisible();

    // 4) Reducir a 1 viajero y crear la reserva real
    const reduceBtn = page.getByRole('button', { name: 'Reducir viajeros' });
    if (await reduceBtn.isVisible()) {
      await reduceBtn.click();
    }

    const bookBtn = page.getByRole('button', { name: /Reservar y pasar al checkout/i });
    await expect(bookBtn).toBeEnabled({ timeout: 10_000 });
    await bookBtn.click();

    // 5) Verificar aterrizaje en Checkout con la reserva creada
    await page.waitForURL('**/checkout/**', { timeout: 15_000 });
    await expect(page.getByText(/Checkout Seguro/i).first()).toBeVisible({ timeout: 10_000 });
    const checkoutUrl = page.url();
    const reservationId = checkoutUrl.split('/checkout/')[1]?.split('?')[0];
    expect(reservationId).toBeTruthy();

    // 6) Volver a Mis Reservas dentro del SPA y cancelar la reserva para liberar el cupo
    await page.getByRole('link', { name: /Volver a Mis Reservas/i }).click();
    await page.waitForURL('**/cuenta', { timeout: 15_000 });
    const cancelBtn = page.getByRole('button', { name: /^Cancelar$/i }).first();
    await expect(cancelBtn).toBeVisible({ timeout: 10_000 });
    await cancelBtn.click();

    // Esperar confirmación visual de cancelación sin errores 5xx
    await expect(page.getByText(/Cancelada|cancelada/i).first()).toBeVisible({ timeout: 10_000 });

    expect(pageErrors, `Errores JS: ${pageErrors.join('; ')}`).toEqual([]);
    expect(server5xx, `Errores 5xx: ${server5xx.join('; ')}`).toEqual([]);
  });

  test('5. Exploración de Hoteles (listado + detalle), Paquetes (listado + detalle) y Movilidad', async ({
    page,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // Hoteles -> Detalle de hotel
    await page.goto('/hoteles', { waitUntil: 'networkidle' });
    await expect(page.locator('h1').first()).toBeVisible();
    const firstHotelLink = page.locator('a[href^="/hoteles/"]').first();
    await expect(firstHotelLink).toBeVisible();
    await firstHotelLink.click();
    await page.waitForURL('**/hoteles/**', { timeout: 15_000 });
    await expect(page.locator('h1').first()).toBeVisible();

    // Paquetes -> Detalle de paquete
    await page.goto('/paquetes', { waitUntil: 'networkidle' });
    await expect(page.locator('h1').first()).toBeVisible();
    const firstPkgLink = page.locator('a[href^="/paquetes/"]').first();
    if ((await firstPkgLink.count()) > 0) {
      await firstPkgLink.click();
      await page.waitForURL('**/paquetes/**', { timeout: 15_000 });
      await expect(page.locator('h1').first()).toBeVisible();
    }

    // Movilidad
    await page.goto('/movilidad', { waitUntil: 'networkidle' });
    await expect(page.locator('h1').first()).toBeVisible();

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });
});
