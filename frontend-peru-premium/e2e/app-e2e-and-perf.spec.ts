import { test, expect, type Page } from '@playwright/test';

const API_BASE = process.env.E2E_API_URL || 'http://localhost:5194';

interface PagePerfMetrics {
  route: string;
  domContentLoadedMs: number;
  loadEventMs: number;
  fcpMs: number | null;
  lcpMs: number | null;
  wallTimeMs: number;
}

async function measureRoute(page: Page, route: string): Promise<PagePerfMetrics> {
  await page.addInitScript(() => {
    (window as unknown as { __lcp?: number }).__lcp = undefined;
    try {
      const po = new PerformanceObserver((list) => {
        const entries = list.getEntries();
        const last = entries[entries.length - 1];
        if (last) {
          (window as unknown as { __lcp?: number }).__lcp = Math.round(last.startTime);
        }
      });
      po.observe({ type: 'largest-contentful-paint', buffered: true });
    } catch {
      // Navegador sin soporte LCP
    }
  });

  const t0 = Date.now();
  const response = await page.goto(route, { waitUntil: 'networkidle' });
  const wallTimeMs = Date.now() - t0;
  expect(response?.status() ?? 200).toBeLessThan(400);

  const nav = await page.evaluate(() => {
    const entry = performance.getEntriesByType('navigation')[0] as PerformanceNavigationTiming | undefined;
    const fcpEntry = performance.getEntriesByName('first-contentful-paint')[0];
    return {
      domContentLoadedMs: entry ? Math.round(entry.domContentLoadedEventEnd) : 0,
      loadEventMs: entry ? Math.round(entry.loadEventEnd) : 0,
      fcpMs: fcpEntry ? Math.round(fcpEntry.startTime) : null,
      lcpMs: (window as unknown as { __lcp?: number }).__lcp ?? null,
    };
  });

  return { route, ...nav, wallTimeMs };
}

test.describe('DMGOTRAVEL — E2E y Rendimiento en Navegador (AC01 + AC10)', () => {
  const perfSummary: PagePerfMetrics[] = [];

  test.afterAll(() => {
    console.log('\n=== RESUMEN WEB VITALS PLAYWRIGHT (Chromium) ===');
    for (const m of perfSummary) {
      console.log(
        `${m.route.padEnd(24)} | wall=${m.wallTimeMs}ms | DCL=${m.domContentLoadedMs}ms | Load=${m.loadEventMs}ms | FCP=${m.fcpMs ?? '-'}ms | LCP=${m.lcpMs ?? '-'}ms`
      );
    }
  });

  test('1. Portal público: carga, renderizado y Web Vitals sin errores JS/5xx', async ({ page }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];

    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // Warmup inicial para que Vite dev compile sus módulos antes de medir Web Vitals
    await page.goto('/', { waitUntil: 'load' });

    const publicRoutes = ['/', '/tours', '/paquetes', '/hoteles', '/movilidad', '/politicas'];
    for (const route of publicRoutes) {
      const m = await measureRoute(page, route);
      perfSummary.push(m);
      await expect(page.locator('main, h1, h2').first()).toBeVisible();
      expect(m.loadEventMs, `Load excesivo en ${route}`).toBeLessThan(5000);
    }

    expect(pageErrors, `Errores JS en consola: ${pageErrors.join('; ')}`).toEqual([]);
    expect(server5xx, `Respuestas 5xx detectadas: ${server5xx.join('; ')}`).toEqual([]);
  });

  test('2. Flujo de viajero: explorar tours, abrir detalle, iniciar sesión y consultar cuenta', async ({ page, request }) => {
    const pageErrors: string[] = [];
    const server5xx: string[] = [];
    page.on('pageerror', (err) => pageErrors.push(err.message));
    page.on('response', (res) => {
      if (res.status() >= 500) server5xx.push(`${res.status()} ${res.url()}`);
    });

    // Preparar cuenta de viajero verificada vía API
    const ts = Date.now();
    const email = `e2e-pw-${ts}@example.test`;
    const password = 'Clave-ficticia-123';
    const reg = await request.post(`${API_BASE}/api/v1/auth/register`, {
      data: { email, password, fullName: 'Viajero Playwright E2E', phone: null },
    });
    expect(reg.status()).toBe(201);

    const tokResp = await request.get(`${API_BASE}/api/v1/auth/dev/verification-token?email=${encodeURIComponent(email)}`);
    const { token } = await tokResp.json();
    const ver = await request.post(`${API_BASE}/api/v1/auth/verify-email`, { data: { token } });
    expect(ver.status()).toBe(200);

    // 1) Explorar tours y abrir detalle del primer tour
    const taskStart = Date.now();
    await page.goto('/tours', { waitUntil: 'networkidle' });
    const firstTourLink = page.locator('a[href^="/tours/"]').first();
    await expect(firstTourLink).toBeVisible();
    const tourHref = await firstTourLink.getAttribute('href');
    expect(tourHref).toBeTruthy();

    const detailMetrics = await measureRoute(page, tourHref!);
    perfSummary.push(detailMetrics);
    await expect(page.locator('h1').first()).toBeVisible();

    // 2) Iniciar sesión en /acceso?mode=login
    await page.goto('/acceso?mode=login', { waitUntil: 'networkidle' });
    await page.locator('input[type="email"]').fill(email);
    await page.locator('input[type="password"]').fill(password);
    await page.locator('button[type="submit"]').click();

    await page.waitForURL('**/cuenta', { timeout: 15_000 });
    await expect(page.locator('h1, h2').first()).toBeVisible();
    const taskDurationMs = Date.now() - taskStart;
    console.log(`Flujo completo viajero (tours -> detalle -> login -> cuenta): ${taskDurationMs}ms`);

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });

  test('3. Flujo administrativo: login admin y navegación por consola de gestión', async ({ page }) => {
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

    const adminRoutes = ['/admin/reportes', '/admin/reservas', '/admin/hoteles', '/admin/clientes', '/admin/auditoria'];
    for (const route of adminRoutes) {
      const m = await measureRoute(page, route);
      perfSummary.push(m);
      await expect(page.locator('h1, h2').first()).toBeVisible();
      expect(m.loadEventMs, `Load excesivo en ${route}`).toBeLessThan(5000);
    }

    expect(pageErrors).toEqual([]);
    expect(server5xx).toEqual([]);
  });
});
