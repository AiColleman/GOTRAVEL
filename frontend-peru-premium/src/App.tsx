import React, { lazy, Suspense } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider } from './context/AuthContext';
import { FavoritesProvider } from './context/FavoritesContext';
import { ToastProvider } from './context/ToastContext';
import { PublicEditorialLayout } from './components/layout/SiteHeaderFooter';
import { AdminEditorialLayout, RequireAuth } from './components/layout/AdminShell';
import {
  AppErrorBoundary,
  RouteBehaviorManager,
  RouteLoadingFallback,
} from './components/layout/RouteEnhancements';
import { HomePage } from './pages/HomePage';
import {
  LegacyExperiencesRedirect,
  PackagesCatalogPage,
  ToursCatalogPage,
} from './pages/ExperiencesCatalogPage';

// Code-splitting por módulo: evita que el visitante público descargue la consola admin ni checkout al inicio
const HotelsCatalogPage = lazy(() =>
  import('./pages/HotelsAndMobilityPages').then((m) => ({ default: m.HotelsCatalogPage }))
);
const HotelDetailPage = lazy(() =>
  import('./pages/HotelsAndMobilityPages').then((m) => ({ default: m.HotelDetailPage }))
);
const MobilityFleetPage = lazy(() =>
  import('./pages/HotelsAndMobilityPages').then((m) => ({ default: m.MobilityFleetPage }))
);
const PoliciesPage = lazy(() =>
  import('./pages/HotelsAndMobilityPages').then((m) => ({ default: m.PoliciesPage }))
);
const ExperienceDetailBookingPage = lazy(() =>
  import('./pages/ExperienceDetailBookingPage').then((m) => ({
    default: m.ExperienceDetailBookingPage,
  }))
);
const CheckoutCulqiPage = lazy(() =>
  import('./pages/CheckoutCulqiPage').then((m) => ({ default: m.CheckoutCulqiPage }))
);
const AuthEditorialPage = lazy(() =>
  import('./pages/AuthEditorialPage').then((m) => ({ default: m.AuthEditorialPage }))
);
const TravelerAccountPage = lazy(() =>
  import('./pages/TravelerAccountPage').then((m) => ({ default: m.TravelerAccountPage }))
);

const AdminReportsPage = lazy(() =>
  import('./pages/admin/AdminReportsAndOperations').then((m) => ({ default: m.AdminReportsPage }))
);
const AdminOperationsPage = lazy(() =>
  import('./pages/admin/AdminReportsAndOperations').then((m) => ({
    default: m.AdminOperationsPage,
  }))
);
const AdminRefundsPage = lazy(() =>
  import('./pages/admin/AdminReportsAndOperations').then((m) => ({ default: m.AdminRefundsPage }))
);
const AdminNotificationsPage = lazy(() =>
  import('./pages/admin/AdminReportsAndOperations').then((m) => ({
    default: m.AdminNotificationsPage,
  }))
);

const AdminOffersPage = lazy(() =>
  import('./pages/admin/AdminCommercialAndGovernance').then((m) => ({
    default: m.AdminOffersPage,
  }))
);
const AdminHotelsPage = lazy(() =>
  import('./pages/admin/AdminCommercialAndGovernance').then((m) => ({
    default: m.AdminHotelsPage,
  }))
);
const AdminMobilityPage = lazy(() =>
  import('./pages/admin/AdminCommercialAndGovernance').then((m) => ({
    default: m.AdminMobilityPage,
  }))
);
const AdminGalleryPage = lazy(() =>
  import('./pages/admin/AdminCommercialAndGovernance').then((m) => ({
    default: m.AdminGalleryPage,
  }))
);
const AdminClientsPage = lazy(() =>
  import('./pages/admin/AdminCommercialAndGovernance').then((m) => ({
    default: m.AdminClientsPage,
  }))
);
const AdminAuditPage = lazy(() =>
  import('./pages/admin/AdminCommercialAndGovernance').then((m) => ({ default: m.AdminAuditPage }))
);
const AdminInfrastructurePage = lazy(() =>
  import('./pages/admin/AdminInfrastructurePage').then((m) => ({
    default: m.AdminInfrastructurePage,
  }))
);

export const AppRoutes: React.FC = () => (
  <>
    <RouteBehaviorManager />
    <Suspense fallback={<RouteLoadingFallback />}>
      <Routes>
        {/* Portal Público y del Viajero */}
        <Route element={<PublicEditorialLayout />}>
          <Route path="/" element={<HomePage />} />

          {/* Secciones Descentralizadas: Tours Turísticos y Paquetes Turísticos */}
          <Route path="/tours" element={<ToursCatalogPage />} />
          <Route path="/tours-turisticos" element={<Navigate to="/tours" replace />} />
          <Route path="/tours/:id" element={<ExperienceDetailBookingPage forcedType="tours" />} />

          <Route path="/paquetes" element={<PackagesCatalogPage />} />
          <Route path="/paquetes-turisticos" element={<Navigate to="/paquetes" replace />} />
          <Route path="/packages" element={<Navigate to="/paquetes" replace />} />
          <Route
            path="/paquetes/:id"
            element={<ExperienceDetailBookingPage forcedType="packages" />}
          />

          {/* Retrocompatibilidad con enlaces previos de /experiencias y /catalogo */}
          <Route path="/experiencias" element={<LegacyExperiencesRedirect />} />
          <Route path="/catalogo" element={<LegacyExperiencesRedirect />} />
          <Route path="/experiencias/:type/:id" element={<ExperienceDetailBookingPage />} />

          <Route path="/hoteles" element={<HotelsCatalogPage />} />
          <Route path="/hoteles/:id" element={<HotelDetailPage />} />
          <Route path="/hotels" element={<Navigate to="/hoteles" replace />} />
          <Route path="/movilidad" element={<MobilityFleetPage />} />
          <Route path="/nosotros" element={<Navigate to="/" replace />} />
          <Route path="/about" element={<Navigate to="/" replace />} />
          <Route path="/politicas" element={<PoliciesPage />} />
          <Route path="/acceso" element={<AuthEditorialPage />} />
          <Route path="/auth/google/callback" element={<AuthEditorialPage />} />
          <Route path="/login" element={<Navigate to="/acceso?mode=login" replace />} />
          <Route path="/register" element={<Navigate to="/acceso?mode=register" replace />} />
          <Route
            path="/cuenta"
            element={
              <RequireAuth>
                <TravelerAccountPage />
              </RequireAuth>
            }
          />
          <Route
            path="/checkout/:reservationId"
            element={
              <RequireAuth>
                <CheckoutCulqiPage />
              </RequireAuth>
            }
          />
        </Route>

        {/* Panel de Administración — 10 secciones especializadas */}
        <Route
          path="/admin"
          element={
            <RequireAuth requireAdmin>
              <AdminEditorialLayout />
            </RequireAuth>
          }
        >
          <Route index element={<Navigate to="/admin/reportes" replace />} />
          <Route path="reportes" element={<AdminReportsPage />} />
          <Route path="reservas" element={<AdminOperationsPage />} />
          <Route path="devoluciones" element={<AdminRefundsPage />} />
          <Route path="notificaciones" element={<AdminNotificationsPage />} />

          <Route path="ofertas" element={<AdminOffersPage />} />
          <Route path="hoteles" element={<AdminHotelsPage />} />
          <Route path="movilidad" element={<AdminMobilityPage />} />
          <Route path="galeria" element={<AdminGalleryPage />} />

          <Route path="clientes" element={<AdminClientsPage />} />
          <Route path="auditoria" element={<AdminAuditPage />} />
          <Route path="infraestructura" element={<AdminInfrastructurePage />} />

          {/* Rutas heredadas redirigidas a sus nuevas secciones dedicadas */}
          <Route path="comercial" element={<Navigate to="/admin/hoteles" replace />} />
          <Route path="gobernanza" element={<Navigate to="/admin/clientes" replace />} />
        </Route>

        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </Suspense>
  </>
);

export const App: React.FC = () => (
  <AppErrorBoundary>
    <ToastProvider>
      <FavoritesProvider>
        <AuthProvider>
          <BrowserRouter>
            <AppRoutes />
          </BrowserRouter>
        </AuthProvider>
      </FavoritesProvider>
    </ToastProvider>
  </AppErrorBoundary>
);

export default App;
