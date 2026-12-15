import { test, expect } from '@playwright/test';

test.describe('DMGOTRAVEL — Consola Administrativa Integral (11 Módulos)', () => {
  test('8. Login Admin y recorrido completo de las 11 secciones administrativas y redirecciones sin errores', async ({
    page,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('input[type="email"]').fill('admin@dmgotravel.com');
    await page.locator('input[type="password"]').fill('Admin-DMGo-2026!');
    await page.locator('button[type="submit"]').click();
    await page.waitForURL('**/admin/**', { timeout: 15_000 });

    const allAdminRoutes = [
      '/admin/reportes',
      '/admin/reservas',
      '/admin/devoluciones',
      '/admin/notificaciones',
      '/admin/ofertas',
      '/admin/hoteles',
      '/admin/movilidad',
      '/admin/galeria',
      '/admin/clientes',
      '/admin/auditoria',
      '/admin/infraestructura',
    ];

    for (const route of allAdminRoutes) {
      const resp = await page.goto(route, { waitUntil: 'networkidle' });
      expect(resp?.status() ?? 200, `Estado inválido en ${route}`).toBeLessThan(400);
      await expect(page.locator('h1, h2').first()).toBeVisible({ timeout: 10_000 });
    }

    // Verificar redirecciones heredadas administrativas
    await page.goto('/admin', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/admin\/reportes/);

    await page.goto('/admin/comercial', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/admin\/hoteles/);

    await page.goto('/admin/gobernanza', { waitUntil: 'networkidle' });
    await expect(page).toHaveURL(/\/admin\/clientes/);

    expect(pageErrors, `Errores JS en panel admin: ${pageErrors.join('; ')}`).toEqual([]);
    expect(server5xx, `Errores 5xx en panel admin: ${server5xx.join('; ')}`).toEqual([]);
  });
});
