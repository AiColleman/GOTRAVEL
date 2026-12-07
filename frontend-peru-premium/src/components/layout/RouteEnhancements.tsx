import React, { useEffect } from 'react';
import { useLocation } from 'react-router-dom';
import { AlertTriangle, Home, RefreshCw } from 'lucide-react';

const ROUTE_TITLES: Array<{ test: (pathname: string) => boolean; title: string }> = [
  { test: (p) => p === '/', title: 'DMGOTRAVEL · Viajes Perú Premium' },
  { test: (p) => p === '/tours', title: 'Tours Turísticos en Perú · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/tours/'), title: 'Detalle de Tour y Reserva · DMGOTRAVEL' },
  { test: (p) => p === '/paquetes', title: 'Paquetes Turísticos Multi-Día · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/paquetes/'), title: 'Detalle de Paquete y Reserva · DMGOTRAVEL' },
  { test: (p) => p === '/hoteles', title: 'Hoteles Aliados en Ayacucho · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/hoteles/'), title: 'Detalle de Hotel y Tarifas · DMGOTRAVEL' },
  { test: (p) => p === '/movilidad', title: 'Flota Turística · DMGOTRAVEL' },
  { test: (p) => p === '/politicas', title: 'Políticas y Términos · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/acceso'), title: 'Acceso de Viajeros · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/cuenta'), title: 'Mi Cuenta y Reservas · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/checkout'), title: 'Checkout Seguro (PEN) · DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/reportes'), title: 'Reportes · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/reservas'), title: 'Reservas · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/devoluciones'), title: 'Devoluciones · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/notificaciones'), title: 'Notificaciones · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/ofertas'), title: 'Ofertas y Salidas · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/hoteles'), title: 'Hoteles Aliados · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/movilidad'), title: 'Movilidad · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/galeria'), title: 'Galería Multimedia · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/clientes'), title: 'Clientes · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin/auditoria'), title: 'Auditoría · Consola Admin DMGOTRAVEL' },
  { test: (p) => p.startsWith('/admin'), title: 'Consola Administrativa · DMGOTRAVEL' },
];

export const RouteBehaviorManager: React.FC = () => {
  const { pathname } = useLocation();

  useEffect(() => {
    if (typeof window !== 'undefined' && typeof window.scrollTo === 'function') {
      window.scrollTo({ top: 0, left: 0, behavior: 'instant' as ScrollBehavior });
    }
    const matched = ROUTE_TITLES.find((entry) => entry.test(pathname));
    document.title = matched ? matched.title : 'DMGOTRAVEL · Viajes Perú Premium';
  }, [pathname]);

  return null;
};

export const RouteLoadingFallback: React.FC = () => (
  <div
    className="max-w-7xl mx-auto px-4 sm:px-8 py-16 space-y-6 animate-pulse"
    role="status"
    aria-live="polite"
    aria-label="Cargando contenido"
  >
    <div className="h-4 w-40 rounded-full bg-[#E5DDD0]" />
    <div className="h-10 w-2/3 max-w-xl rounded-xl bg-[#E5DDD0]" />
    <div className="grid grid-cols-1 md:grid-cols-3 gap-6 pt-4">
      <div className="h-64 rounded-2xl bg-[#EFE9DE]" />
      <div className="h-64 rounded-2xl bg-[#EFE9DE]" />
      <div className="h-64 rounded-2xl bg-[#EFE9DE]" />
    </div>
  </div>
);

interface ErrorBoundaryState {
  hasError: boolean;
}

export class AppErrorBoundary extends React.Component<
  { children: React.ReactNode },
  ErrorBoundaryState
> {
  state: ErrorBoundaryState = { hasError: false };

  static getDerivedStateFromError(): ErrorBoundaryState {
    return { hasError: true };
  }

  override render() {
    if (this.state.hasError) {
      return (
        <div className="min-h-screen bg-[#FAF7F2] flex items-center justify-center px-4 py-16">
          <div className="max-w-md w-full rounded-3xl border border-[#E5DDD0] bg-[#FFFCF8] p-8 text-center space-y-5 shadow-sm">
            <div className="w-12 h-12 rounded-2xl bg-[#FBECE9] text-[#B84A27] flex items-center justify-center mx-auto">
              <AlertTriangle className="w-6 h-6" />
            </div>
            <div className="space-y-2">
              <h1 className="font-editorial text-2xl font-medium text-[#12232E]">
                Ocurrió un imprevisto en esta vista
              </h1>
              <p className="text-xs sm:text-sm text-[#5C6B73] leading-relaxed">
                Tus reservas y datos siguen protegidos. Puedes recargar la página o volver al portal
                principal.
              </p>
            </div>
            <div className="flex flex-wrap items-center justify-center gap-3 pt-2">
              <button
                type="button"
                onClick={() => window.location.reload()}
                className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl bg-[#B84A27] hover:bg-[#943618] text-white text-xs font-bold cursor-pointer"
              >
                <RefreshCw className="w-3.5 h-3.5" />
                Recargar página
              </button>
              <a
                href="/"
                className="inline-flex items-center gap-2 px-4 py-2.5 rounded-xl border border-[#D8CCBA] bg-white hover:border-[#12232E] text-[#12232E] text-xs font-bold"
              >
                <Home className="w-3.5 h-3.5" />
                Volver al inicio
              </a>
            </div>
          </div>
        </div>
      );
    }

    return this.props.children;
  }
}
