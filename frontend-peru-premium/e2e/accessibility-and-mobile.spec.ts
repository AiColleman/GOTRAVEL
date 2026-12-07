import { test, expect } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

test.describe('DMGOTRAVEL — Accesibilidad WCAG 2.1 AA, Responsive Móvil y UX Profesional', () => {
  test('9. Auditoría WCAG 2.1 AA con axe-core (0 violaciones críticas en portal público)', async ({
    page,
  }) => {
    const routes = ['/', '/tours', '/hoteles', '/movilidad', '/politicas', '/acceso?mode=login'];
    const summary: string[] = [];

    for (const route of routes) {
      await page.goto(route, { waitUntil: 'networkidle' });
      const results = await new AxeBuilder({ page })
        .withTags(['wcag2a', 'wcag2aa', 'wcag21aa'])
        .analyze();

      const critical = results.violations.filter((v) => v.impact === 'critical');
      const serious = results.violations.filter((v) => v.impact === 'serious');
      summary.push(
        `${route.padEnd(20)} | passes=${results.passes.length} | critical=${critical.length} | serious=${serious.length} | totalViolations=${results.violations.length}`
      );

      if (critical.length > 0) {
        const details = critical.map((v) => `${v.id}: ${v.help}`).join(' | ');
        expect(critical, `Violaciones WCAG críticas en ${route}: ${details}`).toEqual([]);
      }
    }

    console.log('\n=== RESUMEN ACCESIBILIDAD WCAG 2.1 AA (axe-core) ===');
    for (const line of summary) console.log(line);
  });

  test('10. Responsive Móvil (390×844): cero desbordamiento horizontal y CTA móvil visible', async ({
    page,
  }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500 && !process.env.E2E_FRONTEND_ONLY) {
        server5xx.push(`${res.status()} ${res.url()}`);
      }
    });

    await page.setViewportSize({ width: 390, height: 844 });

    for (const route of ['/', '/tours', '/hoteles', '/movilidad', '/acceso?mode=login']) {
      await page.goto(route, { waitUntil: 'networkidle' });
      await expect(page.locator('main, h1').first()).toBeVisible();
      const overflowPx = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth
      );
      expect(overflowPx, `Desbordamiento horizontal en móvil (${route}): ${overflowPx}px`).toBeLessThanOrEqual(4);
    }

    // Abrir primer tour en móvil y confirmar que la barra fija inferior ("Reservar ahora") es visible
    await page.goto('/tours', { waitUntil: 'networkidle' });
    await page.locator('a[href^="/tours/"]').first().click();
    await page.waitForURL('**/tours/**', { timeout: 15_000 });
    await expect(page.getByRole('button', { name: /Reservar ahora/i })).toBeVisible({
      timeout: 10_000,
    });

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });

  test('11. Títulos dinámicos por ruta y ScrollToTop automático al navegar', async ({ page }) => {
    await page.goto('/', { waitUntil: 'networkidle' });
    await expect(page).toHaveTitle(/DMGOTRAVEL · Viajes Perú Premium/);

    await page.goto('/tours', { waitUntil: 'networkidle' });
    await expect(page).toHaveTitle(/Tours Turísticos/i);

    // Hacer scroll hacia abajo y navegar a un tour: ScrollToTop debe volver al tope (scrollY === 0)
    await page.evaluate(() => window.scrollTo(0, 600));
    await page.locator('a[href^="/tours/"]').first().click();
    await page.waitForURL('**/tours/**', { timeout: 15_000 });
    await expect(page).toHaveTitle(/Detalle de Tour y Reserva/i);
    const scrollY = await page.evaluate(() => window.scrollY);
    expect(scrollY).toBeLessThanOrEqual(5);

    await page.goto('/hoteles', { waitUntil: 'networkidle' });
    await expect(page).toHaveTitle(/Hoteles Aliados/i);

    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await expect(page).toHaveTitle(/Acceso de Viajeros/i);
  });

  test('12. Pantalla dividida /acceso: fotografía editorial sin franja vacía inferior en desktop', async ({
    page,
  }) => {
    await page.setViewportSize({ width: 1366, height: 700 });
    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });

    const heroImg = page.locator('img[alt="Machu Picchu, Cusco"]');
    await expect(heroImg).toBeVisible();

    // Al bajar 48px (ocultando la cinta superior de 36px), la fotografía debe llegar hasta el borde inferior (700px)
    await page.evaluate(() => window.scrollTo(0, 48));
    const loginBox = await heroImg.boundingBox();
    expect(loginBox).not.toBeNull();
    expect(loginBox!.y).toBeLessThanOrEqual(82);
    expect(loginBox!.y + loginBox!.height).toBeGreaterThanOrEqual(698);

    // También verificar en modo Registrarme (columna derecha más alta)
    await page.getByRole('button', { name: 'Registrarme' }).click();
    await page.evaluate(() => window.scrollTo(0, 120));
    const registerBox = await heroImg.boundingBox();
    expect(registerBox).not.toBeNull();
    expect(registerBox!.y).toBeLessThanOrEqual(82);
    expect(registerBox!.y + registerBox!.height).toBeGreaterThanOrEqual(698);
  });
});
