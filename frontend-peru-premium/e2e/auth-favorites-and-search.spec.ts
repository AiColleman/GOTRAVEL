import { test, expect } from '@playwright/test';

test.describe('DMGOTRAVEL — Ciclo de Identidad en UI, Favoritos y Búsqueda Rápida (Spec 005)', () => {
  test('13. Registro completo en UI -> Verificación OTP -> Logout -> Recuperación y cambio de contraseña -> Login', async ({
    page,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    const ts = Date.now();
    const email = `e2e-ui-auth-${ts}@example.test`;
    const initialPassword = 'Clave-Inicial-2026!';
    const updatedPassword = 'Clave-Renovada-2026!';

    // 1) Registro de nuevo viajero íntegramente desde el formulario /acceso?mode=register
    await page.goto('/acceso?mode=register', { waitUntil: 'networkidle' });
    await expect(page.getByRole('heading', { name: /Crea tu cuenta de viajero/i })).toBeVisible();

    await page.locator('#auth-fullname').fill('Valeria Viajera E2E');
    await page.locator('#auth-phone').fill('+51 987 111 222');
    await page.locator('#auth-email').fill(email);
    await page.locator('#auth-password').fill(initialPassword);
    await page.locator('button[type="submit"]').click();

    // 2) Transición automática a verificación de correo y uso de "Obtener Token Dev"
    await expect(page.getByRole('heading', { name: /Verifica tu correo/i })).toBeVisible({
      timeout: 15_000,
    });
    await page.getByRole('button', { name: /Obtener Token Dev/i }).click();
    await expect(page.locator('#auth-otp-token')).not.toHaveValue('', { timeout: 10_000 });
    await page.locator('button[type="submit"]').click();

    // 3) Ingreso verificado a /cuenta y cierre de sesión desde el menú de usuario
    await page.waitForURL('**/cuenta', { timeout: 15_000 });
    await expect(page.getByRole('heading', { name: /Mis Reservas/i })).toBeVisible();

    await page.locator('header button[aria-haspopup="menu"]').click();
    await page.getByRole('menuitem', { name: /Cerrar sesión/i }).click();
    await page.waitForURL((url) => url.pathname === '/', { timeout: 15_000 });

    // 4) Flujo "¿Olvidaste tu clave?" -> solicitud de código -> restablecimiento -> login con nueva contraseña
    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.getByRole('button', { name: /¿Olvidaste tu clave\?/i }).click();
    await expect(page.getByRole('heading', { name: /Recupera tu contraseña/i })).toBeVisible();

    await page.locator('#auth-email').fill(email);
    await page.locator('button[type="submit"]').click();

    await expect(page.getByRole('heading', { name: /Define tu nueva clave/i })).toBeVisible({
      timeout: 15_000,
    });
    await page.getByRole('button', { name: /Obtener Token Dev/i }).click();
    await expect(page.locator('#auth-otp-token')).not.toHaveValue('', { timeout: 10_000 });
    await page.locator('#auth-new-password').fill(updatedPassword);
    await page.locator('button[type="submit"]').click();

    // 5) Iniciar sesión con la contraseña recién restablecida
    await expect(page.getByRole('heading', { name: /Qué bueno verte de nuevo/i })).toBeVisible({
      timeout: 15_000,
    });
    await page.locator('#auth-email').fill(email);
    await page.locator('#auth-password').fill(updatedPassword);
    await page.locator('button[type="submit"]').click();

    await page.waitForURL('**/cuenta', { timeout: 15_000 });
    await expect(page.getByRole('heading', { name: /Mis Reservas/i })).toBeVisible();

    expect(pageErrors, `Errores JS: ${pageErrors.join('; ')}`).toEqual([]);
    expect(server5xx, `Errores 5xx: ${server5xx.join('; ')}`).toEqual([]);
  });

  test('14. Favoritos guardados, buscador rápido global y redirecciones públicas heredadas', async ({
    page,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // 1) Redirecciones heredadas del portal público
    await page.goto('/tours-turisticos', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/tours$/);

    await page.goto('/paquetes-turisticos', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/paquetes$/);

    await page.goto('/hotels', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/hoteles$/);

    await page.goto('/login', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/acceso\?mode=login/);

    // 2) Guardar experiencia en favoritos y gestionar cajón "Mis Guardados"
    await page.goto('/tours', { waitUntil: 'networkidle' });
    const firstSaveBtn = page.locator('button[aria-label^="Guardar "]').first();
    await expect(firstSaveBtn).toBeVisible({ timeout: 10_000 });
    await firstSaveBtn.click();

    await page.locator('header button[aria-label^="Ver favoritos guardados"]').first().click();
    const savedDialog = page.getByRole('dialog', { name: /Experiencias y hoteles guardados/i });
    await expect(savedDialog).toBeVisible();
    await expect(savedDialog.getByText(/Mis Guardados \(1\)/i)).toBeVisible();

    await savedDialog.getByRole('button', { name: /Vaciar lista/i }).click();
    await expect(savedDialog.getByText(/Aún no tienes rutas guardadas/i)).toBeVisible();
    await savedDialog.getByRole('button', { name: /Cerrar guardados/i }).click();

    // 3) Buscador rápido global (Ctrl+K / botón Buscar en cabecera)
    await page.setViewportSize({ width: 1366, height: 768 });
    await page.locator('header button[title*="Buscar experiencias y hoteles"]').click();
    const searchInput = page.locator('input[placeholder*="Buscar"], input[type="search"], input[type="text"]').first();
    await expect(searchInput).toBeVisible({ timeout: 10_000 });
    await searchInput.fill('Ayacucho');
    const firstQuickResult = page
      .locator('button')
      .filter({ hasText: /Tour|Paquete|Hotel Aliado/i })
      .first();
    await expect(firstQuickResult).toBeVisible();
    await firstQuickResult.click();
    await expect(page).toHaveURL(/\/(tours|paquetes|hoteles)\//);

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });
});
