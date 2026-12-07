import { test, expect } from '@playwright/test';

const API_BASE = process.env.E2E_API_URL || 'http://localhost:5194';

test.describe('DMGOTRAVEL — Seguridad de Rutas y Gestión de Perfil (AC04 + AC05)', () => {
  test('6. Protección de rutas privadas y restricción de rol cliente -> /admin', async ({
    page,
    request,
  }) => {
    const pageErrors: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));

    // 1) Visitante anónimo intentando entrar a /cuenta -> redirigido a /acceso
    await page.goto('/cuenta', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/acceso/);

    // 2) Visitante anónimo intentando entrar a /admin/reportes -> redirigido a /acceso
    await page.goto('/admin/reportes', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/acceso/);

    // 3) Crear cliente normal y verificar que NO puede entrar a /admin/clientes
    const ts = Date.now();
    const email = `e2e-sec-${ts}@example.test`;
    const password = 'Clave-ficticia-123';
    const reg = await request.post(`${API_BASE}/api/v1/auth/register`, {
      data: { email, password, fullName: 'Cliente Sin Admin', phone: null },
    });
    expect(reg.status()).toBe(201);

    const tokResp = await request.get(
      `${API_BASE}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`
    );
    const { token } = await tokResp.json();
    await request.post(`${API_BASE}/api/v1/auth/verify-email`, { data: { token } });

    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('input[type="email"]').fill(email);
    await page.locator('input[type="password"]').fill(password);
    await page.locator('button[type="submit"]').click();
    await page.waitForURL('**/cuenta', { timeout: 15_000 });

    await page.goto('/admin/clientes', { waitUntil: 'networkidle' });
    await expect(page).not.toHaveURL(/\/admin\/clientes/);
    expect(pageErrors).toEqual([]);
  });

  test('7. Gestión de perfil de viajero (/cuenta?section=perfil y nueva-reserva)', async ({
    page,
    request,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    const ts = Date.now();
    const email = `e2e-profile-${ts}@example.test`;
    const password = 'Clave-ficticia-123';
    const reg = await request.post(`${API_BASE}/api/v1/auth/register`, {
      data: { email, password, fullName: 'Viajero Inicial', phone: null },
    });
    expect(reg.status()).toBe(201);

    const tokResp = await request.get(
      `${API_BASE}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`
    );
    const { token } = await tokResp.json();
    await request.post(`${API_BASE}/api/v1/auth/verify-email`, { data: { token } });

    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('input[type="email"]').fill(email);
    await page.locator('input[type="password"]').fill(password);
    await page.locator('button[type="submit"]').click();
    await page.waitForURL('**/cuenta', { timeout: 15_000 });

    // Revisar pestaña Nueva Reserva usando navegación SPA
    await page.getByRole('tab', { name: /Nueva Reserva/i }).click();
    await expect(page.getByText(/¿Qué deseas reservar hoy\?/i)).toBeVisible({ timeout: 10_000 });

    // Abrir pestaña Datos de Contacto y actualizar datos del viajero
    await page.getByRole('tab', { name: /Datos de Contacto/i }).click();
    await expect(page.getByText(/Datos del Viajero Titular/i)).toBeVisible({ timeout: 10_000 });

    const nameInput = page.locator('#perfil input[type="text"]').first();
    await expect(nameInput).toBeVisible();
    await nameInput.fill('Viajero Actualizado E2E');

    const saveRespPromise = page.waitForResponse(
      (res) => res.url().includes('/api/v1/profile') && res.request().method() === 'PUT'
    );
    const saveBtn = page.locator('#perfil button[type="submit"]').first();
    await saveBtn.click();
    const saveResp = await saveRespPromise;
    expect(saveResp.status()).toBe(200);

    // Verificar que el cambio persistió en el backend
    const updatedProfile = await saveResp.json();
    expect(updatedProfile.fullName).toBe('Viajero Actualizado E2E');

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });
});
