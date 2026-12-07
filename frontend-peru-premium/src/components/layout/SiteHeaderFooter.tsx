import React, { useEffect, useMemo, useRef, useState } from 'react';
import { Link, NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import {
  ArrowUp,
  ArrowUpRight,
  ChevronDown,
  Heart,
  LayoutDashboard,
  LogOut,
  Menu,
  MessageCircle,
  Search,
  ShieldCheck,
  Sparkles,
  Trash2,
  UserRound,
  Wifi,
  WifiOff,
  X,
} from 'lucide-react';
import { useAuth } from '../../context/AuthContext';
import { useFavorites } from '../../context/FavoritesContext';
import { formatPen } from '../../lib/format';
import {
  DMGO_AGENCY_CONTACT,
  extractHotelEditorialMeta,
  inferDestination,
  SHOWCASE_HOTELS,
  SHOWCASE_PACKAGES,
  SHOWCASE_TOURS,
} from '../../lib/peruCatalog';
import { BrandLogo, PeruPhoto } from '../ui/EditorialPrimitives';

const NAV_ITEMS = [
  { to: '/', label: 'Inicio', end: true },
  { to: '/tours', label: 'Tours Turísticos' },
  { to: '/paquetes', label: 'Paquetes Turísticos' },
  { to: '/hoteles', label: 'Hoteles Aliados' },
  { to: '/movilidad', label: 'Flota Turística' },
];

export const PublicEditorialLayout: React.FC = () => {
  const { user, isAuthenticated, isAdmin, isDemoSession, apiOnline, logout } = useAuth();
  const { items: savedItems, removeSaved, clearSaved } = useFavorites();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [userMenuOpen, setUserMenuOpen] = useState(false);
  const [searchOpen, setSearchOpen] = useState(false);
  const [savedOpen, setSavedOpen] = useState(false);
  const [quickQuery, setQuickQuery] = useState('');
  const [scrolled, setScrolled] = useState(false);
  const [showBackToTop, setShowBackToTop] = useState(false);
  const userMenuRef = useRef<HTMLDivElement | null>(null);
  const navigate = useNavigate();
  const { pathname } = useLocation();

  useEffect(() => {
    setMobileOpen(false);
    setUserMenuOpen(false);
    setSearchOpen(false);
    setSavedOpen(false);
  }, [pathname]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setSearchOpen((prev) => !prev);
      } else if (e.key === 'Escape') {
        setUserMenuOpen(false);
        setSearchOpen(false);
        setSavedOpen(false);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);

  useEffect(() => {
    if (!userMenuOpen) return;
    const onClickOutside = (e: MouseEvent) => {
      if (userMenuRef.current && !userMenuRef.current.contains(e.target as Node)) {
        setUserMenuOpen(false);
      }
    };
    document.addEventListener('mousedown', onClickOutside);
    return () => document.removeEventListener('mousedown', onClickOutside);
  }, [userMenuOpen]);

  const formattedFirstName = useMemo(() => {
    const raw = user?.fullName?.trim().split(/\s+/)[0] ?? '';
    if (!raw) return 'Viajero';
    return raw.charAt(0).toUpperCase() + raw.slice(1);
  }, [user?.fullName]);

  const userInitials = useMemo(() => {
    const parts = (user?.fullName ?? '').trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'V';
    if (parts.length === 1) return parts[0]!.charAt(0).toUpperCase();
    return `${parts[0]!.charAt(0)}${parts[1]!.charAt(0)}`.toUpperCase();
  }, [user?.fullName]);

  const quickSearchIndex = useMemo(() => {
    const tours = SHOWCASE_TOURS.map((t) => ({
      id: t.id,
      kind: 'Tour' as const,
      category: 'tour' as const,
      title: t.name,
      subtitle: `${t.destinationHint || inferDestination(t.name)} · Full Day`,
      price: formatPen(t.price),
      href: `/tours/${t.id}`,
      imageUrl: t.images[0]?.url,
    }));
    const packages = SHOWCASE_PACKAGES.map((p) => ({
      id: p.id,
      kind: 'Paquete' as const,
      category: 'package' as const,
      title: p.name,
      subtitle: `${p.destinationHint || inferDestination(p.name)} · ${p.durationDays} días`,
      price: formatPen(p.price),
      href: `/paquetes/${p.id}`,
      imageUrl: p.images[0]?.url,
    }));
    const hotels = SHOWCASE_HOTELS.map((h) => {
      const meta = extractHotelEditorialMeta(h);
      return {
        id: h.id,
        kind: 'Hotel Aliado' as const,
        category: 'hotel' as const,
        title: h.name,
        subtitle: `${meta.destination} · ${meta.proximity}`,
        price: h.lowestBasePrice ? `Desde ${formatPen(h.lowestBasePrice)}` : 'Consultar',
        href: `/hoteles/${h.id}`,
        imageUrl: h.images[0]?.url,
      };
    });
    return [...tours, ...packages, ...hotels];
  }, []);

  const filteredQuickResults = useMemo(() => {
    const q = quickQuery.trim().toLowerCase();
    if (!q) return quickSearchIndex.slice(0, 6);
    return quickSearchIndex
      .filter((entry) => `${entry.title} ${entry.subtitle} ${entry.kind}`.toLowerCase().includes(q))
      .slice(0, 8);
  }, [quickQuery, quickSearchIndex]);

  useEffect(() => {
    const onScroll = () => {
      const y = window.scrollY;
      setScrolled(y > 12);
      setShowBackToTop(y > 460);
    };
    onScroll();
    window.addEventListener('scroll', onScroll, { passive: true });
    return () => window.removeEventListener('scroll', onScroll);
  }, []);

  useEffect(() => {
    if (!mobileOpen) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setMobileOpen(false);
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [mobileOpen]);

  const handleLogout = async () => {
    await logout();
    setMobileOpen(false);
    navigate('/');
  };

  // Ocultamos el asistente flotante en login/checkout y en vistas con CTA móvil fijo inferior
  const hasStickyMobileBookingBar =
    pathname.startsWith('/tours/') ||
    pathname.startsWith('/paquetes/') ||
    pathname.startsWith('/experiencias/') ||
    pathname.startsWith('/hoteles/');
  const hideFloatingAssist = pathname.startsWith('/acceso') || pathname.startsWith('/checkout');
  const whatsappClean = DMGO_AGENCY_CONTACT.phones[0].replace(/\s+/g, '');
  const whatsappHref = `https://wa.me/51${whatsappClean}?text=${encodeURIComponent(
    'Hola DM GO TRAVEL, me gustaría recibir asesoría para planificar mi viaje en Perú.'
  )}`;

  return (
    <div className="min-h-screen flex flex-col bg-[#FAF7F2] text-[#12232E]">
      <a
        href="#contenido-principal"
        className="sr-only focus:not-sr-only focus:fixed focus:top-3 focus:left-3 focus:z-50 focus:px-4 focus:py-2 focus:rounded-lg focus:bg-[#12232E] focus:text-white text-xs font-semibold"
      >
        Saltar al contenido principal
      </a>

      {/* Cinta superior editorial amigable */}
      <div
        role="region"
        aria-label="Información oficial y estado del servicio"
        className="bg-[#12232E] text-[#FAF7F2] border-b border-white/10"
      >
        <div className="max-w-7xl mx-auto px-4 sm:px-8 min-h-9 py-1.5 flex flex-wrap items-center justify-between gap-3 text-[11px]">
          <span className="inline-flex items-center gap-2 text-[#FAF7F2]/90">
            <Sparkles className="w-3.5 h-3.5 text-[#C89B54]" />
            <span>
              <strong>{DMGO_AGENCY_CONTACT.brand}</strong> · Experiencias y hoteles aliados en Perú
              con tarifas oficiales en Soles (<span className="font-mono">PEN</span>)
            </span>
          </span>

          <div className="flex items-center gap-4">
            <span className="hidden sm:inline text-[#FAF7F2]/80">
              Atención WhatsApp: <strong>{DMGO_AGENCY_CONTACT.phones[0]}</strong> ·{' '}
              <strong>{DMGO_AGENCY_CONTACT.phones[1]}</strong>
            </span>

            {apiOnline === true ? (
              <span className="inline-flex items-center gap-1.5 text-[#8BE0B9] font-medium">
                <Wifi className="w-3.5 h-3.5" />
                Reservas en línea activas
              </span>
            ) : apiOnline === false ? (
              <span className="inline-flex items-center gap-1.5 text-[#F2CB88] font-medium">
                <WifiOff className="w-3.5 h-3.5" />
                {import.meta.env.DEV ||
                import.meta.env.VITE_ENABLE_DEMO_LOGIN === 'true' ||
                isDemoSession
                  ? 'Modo exploración interactiva'
                  : 'Reconectando servicio en línea'}
              </span>
            ) : (
              <span className="text-[#FAF7F2]/60">Conectando...</span>
            )}

            {isDemoSession && (
              <span className="px-2 py-0.5 rounded bg-[#C89B54]/20 text-[#F2CB88] text-[10px] font-semibold">
                Sesión de prueba
              </span>
            )}
          </div>
        </div>
      </div>

      {/* Header Editorial Sticky */}
      <header
        className={`sticky top-0 z-40 h-20 backdrop-blur-md border-b transition-all duration-200 ${
          scrolled
            ? 'bg-[#FAF7F2]/96 border-[#D8CCBA] shadow-[0_10px_30px_-18px_rgba(18,35,46,0.18)]'
            : 'bg-[#FAF7F2]/92 border-[#E5DDD0]'
        }`}
      >
        <div className="max-w-7xl mx-auto px-4 sm:px-8 h-full flex items-center justify-between gap-4 xl:gap-6">
          <Link to="/" onClick={() => setMobileOpen(false)} className="shrink-0">
            <BrandLogo />
          </Link>

          <nav
            className="hidden lg:flex items-center gap-4 xl:gap-6 whitespace-nowrap"
            aria-label="Navegación principal"
          >
            {NAV_ITEMS.map((item) => (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.end}
                className={({ isActive }) =>
                  `relative py-2 text-[13px] font-semibold tracking-wide transition-colors ${
                    isActive
                      ? 'text-[#B84A27] after:content-[""] after:absolute after:left-0 after:right-0 after:-bottom-[22px] after:h-[2px] after:bg-[#B84A27]'
                      : 'text-[#5C6B73] hover:text-[#12232E]'
                  }`
                }
              >
                {item.label}
              </NavLink>
            ))}
          </nav>

          <div className="hidden lg:flex items-center gap-2.5">
            <button
              type="button"
              onClick={() => setSearchOpen(true)}
              title="Buscar experiencias y hoteles (Ctrl+K)"
              className="inline-flex items-center gap-2 px-3 py-2 rounded-xl border border-[#E5DDD0] bg-[#FFFCF8] hover:border-[#B84A27] text-xs font-medium text-[#5C6B73] hover:text-[#12232E] transition-colors cursor-pointer"
            >
              <Search className="w-3.5 h-3.5 text-[#B84A27]" />
              <span className="sr-only xl:not-sr-only">Buscar</span>
              <kbd
                aria-hidden="true"
                className="hidden xl:inline px-1.5 py-0.5 rounded bg-[#F3EDE2] text-[10px] font-mono text-[#5C6B73] whitespace-nowrap"
              >
                Ctrl K
              </kbd>
            </button>

            <button
              type="button"
              onClick={() => setSavedOpen(true)}
              aria-label={`Ver favoritos guardados (${savedItems.length})`}
              className="relative p-2.5 rounded-xl border border-[#E5DDD0] bg-[#FFFCF8] hover:border-[#B84A27] text-[#12232E] hover:text-[#B84A27] transition-colors cursor-pointer"
            >
              <Heart
                className={`w-4 h-4 ${
                  savedItems.length > 0 ? 'fill-[#B84A27] text-[#B84A27]' : ''
                }`}
              />
              {savedItems.length > 0 && (
                <span className="absolute -top-1.5 -right-1.5 min-w-[18px] h-[18px] px-1 rounded-full bg-[#B84A27] text-white text-[10px] font-bold flex items-center justify-center">
                  {savedItems.length}
                </span>
              )}
            </button>

            {isAuthenticated && user ? (
              <div ref={userMenuRef} className="relative">
                <button
                  type="button"
                  onClick={() => setUserMenuOpen((o) => !o)}
                  aria-expanded={userMenuOpen}
                  aria-haspopup="menu"
                  className="inline-flex items-center gap-2 pl-1.5 pr-3 py-1.5 rounded-full border border-[#E5DDD0] bg-[#FFFCF8] hover:border-[#B84A27] text-xs font-semibold text-[#12232E] transition-colors cursor-pointer"
                >
                  <span className="w-7 h-7 rounded-full bg-[#12232E] text-[#FAF7F2] text-[11px] font-bold flex items-center justify-center">
                    {userInitials}
                  </span>
                  <span className="max-w-[110px] truncate">{formattedFirstName}</span>
                  <ChevronDown
                    className={`w-3.5 h-3.5 text-[#5C6B73] transition-transform ${
                      userMenuOpen ? 'rotate-180' : ''
                    }`}
                  />
                </button>

                {userMenuOpen && (
                  <div
                    role="menu"
                    className="absolute right-0 mt-2 w-60 rounded-2xl border border-[#D8CCBA] bg-[#FFFCF8] shadow-2xl p-2 z-50 animate-fade-in"
                  >
                    <div className="px-3 py-2.5 border-b border-[#E5DDD0] mb-1">
                      <p className="text-xs font-bold text-[#12232E] truncate">{user.fullName}</p>
                      <p className="text-[11px] text-[#5C6B73] truncate">{user.email}</p>
                    </div>

                    {isAdmin && (
                      <Link
                        role="menuitem"
                        to="/admin/reportes"
                        onClick={() => setUserMenuOpen(false)}
                        className="flex items-center gap-2.5 px-3 py-2 rounded-xl text-xs font-semibold text-[#12232E] hover:bg-[#F3EDE2] transition-colors"
                      >
                        <LayoutDashboard className="w-4 h-4 text-[#B84A27]" />
                        Consola Administrativa
                      </Link>
                    )}

                    <Link
                      role="menuitem"
                      to="/cuenta"
                      onClick={() => setUserMenuOpen(false)}
                      className="flex items-center gap-2.5 px-3 py-2 rounded-xl text-xs font-semibold text-[#12232E] hover:bg-[#F3EDE2] transition-colors"
                    >
                      <UserRound className="w-4 h-4 text-[#1B5E4A]" />
                      Mis Reservas y Panel
                    </Link>

                    <button
                      role="menuitem"
                      type="button"
                      onClick={() => {
                        setUserMenuOpen(false);
                        setSavedOpen(true);
                      }}
                      className="w-full flex items-center justify-between px-3 py-2 rounded-xl text-xs font-semibold text-[#12232E] hover:bg-[#F3EDE2] transition-colors cursor-pointer"
                    >
                      <span className="inline-flex items-center gap-2.5">
                        <Heart className="w-4 h-4 text-[#B84A27]" />
                        Mis Guardados
                      </span>
                      <span className="px-2 py-0.5 rounded-full bg-[#F3EDE2] text-[10px] font-bold">
                        {savedItems.length}
                      </span>
                    </button>

                    <div className="my-1 border-t border-[#E5DDD0]" />

                    <button
                      role="menuitem"
                      type="button"
                      onClick={() => void handleLogout()}
                      className="w-full flex items-center gap-2.5 px-3 py-2 rounded-xl text-xs font-semibold text-[#943618] hover:bg-[#FBECE9] transition-colors cursor-pointer"
                    >
                      <LogOut className="w-4 h-4" />
                      Cerrar sesión
                    </button>
                  </div>
                )}
              </div>
            ) : (
              <Link
                to="/acceso"
                className="px-3.5 py-2 rounded-xl text-xs font-semibold text-[#12232E] hover:text-[#B84A27] transition-colors"
              >
                Ingresar
              </Link>
            )}

            <Link
              to="/paquetes"
              className="inline-flex items-center gap-1.5 px-4 py-2.5 rounded-xl bg-[#B84A27] hover:bg-[#943618] text-white text-xs font-semibold shadow-sm transition-colors whitespace-nowrap"
            >
              Planear mi viaje
              <ArrowUpRight className="w-3.5 h-3.5" />
            </Link>
          </div>

          <div className="flex lg:hidden items-center gap-2">
            <button
              type="button"
              onClick={() => setSearchOpen(true)}
              aria-label="Buscar experiencias"
              className="w-10 h-10 rounded-xl border border-[#E5DDD0] bg-[#FFFCF8] text-[#12232E] inline-flex items-center justify-center cursor-pointer"
            >
              <Search className="w-4 h-4 text-[#B84A27]" />
            </button>
            <button
              type="button"
              onClick={() => setSavedOpen(true)}
              aria-label={`Ver favoritos guardados (${savedItems.length})`}
              className="relative w-10 h-10 rounded-xl border border-[#E5DDD0] bg-[#FFFCF8] text-[#12232E] inline-flex items-center justify-center cursor-pointer"
            >
              <Heart
                className={`w-4 h-4 ${
                  savedItems.length > 0 ? 'fill-[#B84A27] text-[#B84A27]' : ''
                }`}
              />
              {savedItems.length > 0 && (
                <span className="absolute -top-1.5 -right-1.5 min-w-[18px] h-[18px] px-1 rounded-full bg-[#B84A27] text-white text-[10px] font-bold flex items-center justify-center">
                  {savedItems.length}
                </span>
              )}
            </button>
            <button
              type="button"
              onClick={() => setMobileOpen((o) => !o)}
              aria-label={mobileOpen ? 'Cerrar menú' : 'Abrir menú'}
              aria-expanded={mobileOpen}
              className="w-10 h-10 rounded-xl border border-[#E5DDD0] bg-[#FFFCF8] text-[#12232E] inline-flex items-center justify-center cursor-pointer"
            >
              {mobileOpen ? <X className="w-5 h-5" /> : <Menu className="w-5 h-5" />}
            </button>
          </div>
        </div>

        {mobileOpen && (
          <>
            <div
              aria-hidden="true"
              onClick={() => setMobileOpen(false)}
              className="lg:hidden fixed inset-x-0 top-20 bottom-0 bg-[#0B1720]/35 backdrop-blur-[2px] z-30"
            />
            <nav
              aria-label="Navegación móvil"
              className="lg:hidden relative z-40 bg-[#FFFCF8] border-b border-[#D8CCBA] px-4 py-5 space-y-2 shadow-2xl animate-fade-in"
            >
              {NAV_ITEMS.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={item.end}
                  onClick={() => setMobileOpen(false)}
                  className={({ isActive }) =>
                    `block px-3.5 py-2.5 rounded-xl text-sm font-semibold transition-colors ${
                      isActive ? 'bg-[#F7EAE4] text-[#B84A27]' : 'text-[#12232E] hover:bg-[#FAF7F2]'
                    }`
                  }
                >
                  {item.label}
                </NavLink>
              ))}

              <div className="pt-3 mt-3 border-t border-[#E5DDD0] flex flex-col gap-2">
                {isAuthenticated && user ? (
                  <>
                    <Link
                      to="/cuenta"
                      onClick={() => setMobileOpen(false)}
                      className="px-3.5 py-2.5 rounded-xl bg-[#F3EDE2] text-sm font-semibold text-[#12232E]"
                    >
                      Mi Cuenta · {user.fullName}
                    </Link>
                    {isAdmin && (
                      <Link
                        to="/admin/reportes"
                        onClick={() => setMobileOpen(false)}
                        className="px-3.5 py-2.5 rounded-xl bg-[#12232E] text-sm font-semibold text-white"
                      >
                        Consola Administrativa
                      </Link>
                    )}
                    <button
                      type="button"
                      onClick={() => void handleLogout()}
                      className="px-3.5 py-2.5 rounded-xl border border-[#E5DDD0] text-left text-sm font-semibold text-[#B84A27]"
                    >
                      Cerrar sesión
                    </button>
                  </>
                ) : (
                  <Link
                    to="/acceso"
                    onClick={() => setMobileOpen(false)}
                    className="px-3.5 py-2.5 rounded-xl bg-[#B84A27] text-center text-sm font-semibold text-white"
                  >
                    Ingresar / Crear cuenta
                  </Link>
                )}

                <a
                  href={whatsappHref}
                  target="_blank"
                  rel="noopener noreferrer"
                  className="px-3.5 py-2.5 rounded-xl border border-[#B6DEC9] bg-[#E7F3EE] text-center text-xs font-bold text-[#15523F] inline-flex items-center justify-center gap-1.5"
                >
                  <MessageCircle className="w-3.5 h-3.5" />
                  Atención WhatsApp · {DMGO_AGENCY_CONTACT.phones[0]}
                </a>
              </div>
            </nav>
          </>
        )}
      </header>

      <main id="contenido-principal" className="flex-1">
        <Outlet />
      </main>

      {/* Asistente Flotante ubicado a la derecha para jamás obstruir lectura ni métricas */}
      {!hideFloatingAssist && (
        <aside
          aria-label="Asistencia rápida"
          className={`fixed bottom-4 right-4 sm:bottom-5 sm:right-5 z-30 items-center gap-2 ${
            hasStickyMobileBookingBar ? 'hidden lg:flex' : 'flex'
          }`}
        >
          {showBackToTop && (
            <button
              type="button"
              onClick={() => window.scrollTo({ top: 0, behavior: 'smooth' })}
              aria-label="Volver arriba"
              className="w-10 h-10 rounded-full bg-[#FFFCF8] hover:bg-[#B84A27] text-[#12232E] hover:text-white border border-[#D8CCBA] shadow-md flex items-center justify-center transition-colors cursor-pointer animate-fade-in"
            >
              <ArrowUp className="w-4 h-4" />
            </button>
          )}

          <a
            href={whatsappHref}
            target="_blank"
            rel="noopener noreferrer"
            aria-label="WhatsApp Concierge — Consultar con un asesor de DM GO TRAVEL"
            className="inline-flex items-center gap-2 p-3 sm:px-4 sm:py-2.5 rounded-full bg-[#12232E] hover:bg-[#1B5E4A] text-[#FAF7F2] text-xs font-semibold shadow-xl border border-white/15 transition-colors"
          >
            <MessageCircle className="w-4 h-4 text-[#8BE0B9]" />
            <span className="hidden sm:inline">WhatsApp Concierge</span>
          </a>
        </aside>
      )}

      {/* Modal de Búsqueda Instantánea Global (Ctrl+K) */}
      {searchOpen && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label="Buscador instantáneo de experiencias y hoteles"
          onClick={() => setSearchOpen(false)}
          className="fixed inset-0 z-50 bg-[#0B1720]/55 backdrop-blur-xs flex items-start justify-center px-4 pt-20 sm:pt-24 animate-fade-in"
        >
          <div
            onClick={(e) => e.stopPropagation()}
            className="w-full max-w-2xl rounded-2xl border border-[#D8CCBA] bg-[#FFFCF8] shadow-2xl overflow-hidden"
          >
            <div className="flex items-center gap-3 px-5 py-4 border-b border-[#E5DDD0]">
              <Search className="w-5 h-5 text-[#B84A27] shrink-0" />
              <input
                type="search"
                autoFocus
                value={quickQuery}
                onChange={(e) => setQuickQuery(e.target.value)}
                placeholder="Busca Machu Picchu, Aguas Turquesas, Colca, Hotel Sumaq..."
                aria-label="Escribir destino, tour o hotel"
                className="flex-1 bg-transparent text-sm text-[#12232E] placeholder:text-[#5C6B73] border-none focus:ring-0 focus:shadow-none outline-none"
              />
              <button
                type="button"
                onClick={() => setSearchOpen(false)}
                aria-label="Cerrar buscador"
                className="p-1.5 rounded-lg text-[#5C6B73] hover:bg-[#F3EDE2] cursor-pointer"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <div className="max-h-[60vh] overflow-y-auto p-3 space-y-1.5">
              {filteredQuickResults.length === 0 ? (
                <div className="py-10 text-center text-xs text-[#5C6B73]">
                  No encontramos coincidencias para «{quickQuery}». Prueba con Cusco, Ayacucho o
                  Arequipa.
                </div>
              ) : (
                filteredQuickResults.map((item) => (
                  <button
                    key={`${item.kind}-${item.id}`}
                    type="button"
                    onClick={() => {
                      setSearchOpen(false);
                      navigate(item.href);
                    }}
                    className="w-full flex items-center gap-3.5 p-2.5 rounded-2xl hover:bg-[#F3EDE2]/75 text-left transition-colors cursor-pointer group"
                  >
                    <div className="w-14 h-14 rounded-xl overflow-hidden bg-[#F3EDE2] shrink-0">
                      <PeruPhoto
                        src={item.imageUrl}
                        alt={item.title}
                        category={item.category}
                        className="w-full h-full object-cover"
                      />
                    </div>
                    <div className="flex-1 min-w-0">
                      <span className="text-[10px] font-bold uppercase tracking-wider text-[#B84A27]">
                        {item.kind}
                      </span>
                      <p className="text-sm font-semibold text-[#12232E] truncate group-hover:text-[#B84A27]">
                        {item.title}
                      </p>
                      <p className="text-[11px] text-[#5C6B73] truncate">{item.subtitle}</p>
                    </div>
                    <div className="text-right shrink-0">
                      <span className="font-editorial text-base font-semibold text-[#12232E] tabular-nums">
                        {item.price}
                      </span>
                    </div>
                  </button>
                ))
              )}
            </div>
          </div>
        </div>
      )}

      {/* Drawer / Modal de Favoritos Guardados */}
      {savedOpen && (
        <div
          role="dialog"
          aria-modal="true"
          aria-label="Experiencias y hoteles guardados"
          onClick={() => setSavedOpen(false)}
          className="fixed inset-0 z-50 bg-[#0B1720]/55 backdrop-blur-xs flex justify-end animate-fade-in"
        >
          <div
            onClick={(e) => e.stopPropagation()}
            className="w-full max-w-md h-full bg-[#FFFCF8] border-l border-[#D8CCBA] shadow-2xl flex flex-col"
          >
            <div className="px-6 py-5 border-b border-[#E5DDD0] flex items-center justify-between">
              <div>
                <p className="text-[10px] font-bold uppercase tracking-[0.2em] text-[#B84A27]">
                  Lista de deseos
                </p>
                <h2 className="font-editorial text-2xl font-medium text-[#12232E]">
                  Mis Guardados ({savedItems.length})
                </h2>
              </div>
              <button
                type="button"
                onClick={() => setSavedOpen(false)}
                aria-label="Cerrar guardados"
                className="p-2 rounded-xl hover:bg-[#F3EDE2] text-[#5C6B73] cursor-pointer"
              >
                <X className="w-5 h-5" />
              </button>
            </div>

            <div className="flex-1 overflow-y-auto p-5 space-y-3">
              {savedItems.length === 0 ? (
                <div className="py-16 text-center space-y-3">
                  <Heart className="w-8 h-8 text-[#D2C6B4] mx-auto" />
                  <p className="font-editorial text-xl text-[#12232E]">
                    Aún no tienes rutas guardadas
                  </p>
                  <p className="text-xs text-[#5C6B73] max-w-xs mx-auto leading-relaxed">
                    Pulsa el corazón ♥ en cualquier tour, paquete u hotel aliado para compararlos
                    antes de reservar.
                  </p>
                </div>
              ) : (
                savedItems.map((fav) => (
                  <div
                    key={fav.id}
                    className="p-3 rounded-2xl border border-[#E5DDD0] bg-[#FAF7F2] flex items-center gap-3"
                  >
                    <div className="w-16 h-16 rounded-xl overflow-hidden bg-[#F3EDE2] shrink-0">
                      <PeruPhoto
                        src={fav.imageUrl}
                        alt={fav.title}
                        category={fav.kind}
                        className="w-full h-full object-cover"
                      />
                    </div>
                    <div className="flex-1 min-w-0">
                      <button
                        type="button"
                        onClick={() => {
                          setSavedOpen(false);
                          navigate(fav.href);
                        }}
                        className="text-left text-xs font-bold text-[#12232E] hover:text-[#B84A27] line-clamp-1 cursor-pointer"
                      >
                        {fav.title}
                      </button>
                      <p className="text-[11px] text-[#5C6B73] truncate mt-0.5">{fav.subtitle}</p>
                      <p className="font-editorial text-base font-semibold text-[#12232E] mt-1">
                        {fav.priceLabel}
                      </p>
                    </div>
                    <button
                      type="button"
                      onClick={() => removeSaved(fav.id)}
                      aria-label={`Quitar ${fav.title}`}
                      className="p-2 rounded-lg text-[#5C6B73] hover:text-[#943618] hover:bg-[#FBECE9] cursor-pointer"
                    >
                      <Trash2 className="w-4 h-4" />
                    </button>
                  </div>
                ))
              )}
            </div>

            {savedItems.length > 0 && (
              <div className="p-4 border-t border-[#E5DDD0] flex items-center justify-between gap-3">
                <button
                  type="button"
                  onClick={clearSaved}
                  className="text-xs font-semibold text-[#5C6B73] hover:text-[#943618] cursor-pointer"
                >
                  Vaciar lista
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setSavedOpen(false);
                    navigate('/tours');
                  }}
                  className="px-4 py-2.5 rounded-xl bg-[#B84A27] text-white text-xs font-bold cursor-pointer"
                >
                  Seguir explorando
                </button>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Footer Nocturno Andino */}
      <footer className="bg-[#12232E] text-[#FAF7F2] pt-16 pb-10 border-t border-white/10">
        <div className="max-w-7xl mx-auto px-4 sm:px-8">
          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-12 gap-10 pb-12 border-b border-white/10">
            <div className="lg:col-span-4 space-y-4">
              <BrandLogo inverse />
              <p className="text-xs text-[#FAF7F2]/75 leading-relaxed max-w-sm">
                Agencia y operadora turística peruana. Reunimos experiencias de autor, casonas y
                hoteles aliados verificados y pagos seguros en una sola reserva clara y sin cargos
                ocultos.
              </p>
              <div className="inline-flex items-center gap-2 px-3 py-1.5 rounded-full bg-white/5 border border-white/10 text-[10px] text-[#C89B54] uppercase tracking-widest font-semibold">
                <ShieldCheck className="w-3.5 h-3.5" />
                Tarifas Oficiales en Soles (PEN) · Tarjeta &amp; Yape
              </div>
            </div>

            <div className="lg:col-span-3 space-y-3">
              <h2 className="text-[11px] font-bold uppercase tracking-[0.18em] text-[#C89B54]">
                Explorar Perú
              </h2>
              <ul className="space-y-2.5 text-xs text-[#FAF7F2]/80">
                <li>
                  <Link to="/tours" className="hover:text-white transition-colors">
                    Tours Turísticos
                  </Link>
                </li>
                <li>
                  <Link to="/paquetes" className="hover:text-white transition-colors">
                    Paquetes Turísticos
                  </Link>
                </li>
                <li>
                  <Link to="/hoteles" className="hover:text-white transition-colors">
                    Casonas &amp; Hoteles Aliados
                  </Link>
                </li>
                <li>
                  <Link to="/movilidad" className="hover:text-white transition-colors">
                    Flota Turística Informativa
                  </Link>
                </li>
              </ul>
            </div>

            <div className="lg:col-span-2 space-y-3">
              <h2 className="text-[11px] font-bold uppercase tracking-[0.18em] text-[#C89B54]">
                Viajero
              </h2>
              <ul className="space-y-2.5 text-xs text-[#FAF7F2]/80">
                <li>
                  <Link to="/cuenta" className="hover:text-white transition-colors">
                    Mis Reservas &amp; Estado
                  </Link>
                </li>
                <li>
                  <Link to="/cuenta?section=perfil" className="hover:text-white transition-colors">
                    Mi Perfil &amp; Datos
                  </Link>
                </li>
                <li>
                  <Link to="/acceso" className="hover:text-white transition-colors">
                    Iniciar Sesión / Registro
                  </Link>
                </li>
              </ul>
            </div>

            <div className="lg:col-span-3 space-y-3">
              <h2 className="text-[11px] font-bold uppercase tracking-[0.18em] text-[#C89B54]">
                Ayuda &amp; Políticas
              </h2>
              <ul className="space-y-2.5 text-xs text-[#FAF7F2]/80">
                <li>
                  <Link to="/politicas?section=terms" className="hover:text-white transition-colors">
                    Términos, Cancelaciones y Reembolsos
                  </Link>
                </li>
                <li>
                  <Link
                    to="/politicas?section=privacy"
                    className="hover:text-white transition-colors"
                  >
                    Política de Privacidad y Datos
                  </Link>
                </li>
                <li>
                  <Link
                    to={isAdmin ? '/admin/reportes' : '/acceso?mode=login&returnTo=/admin/reportes'}
                    className="inline-flex items-center gap-1 text-[#C89B54] hover:text-white transition-colors font-semibold"
                  >
                    Acceso Administrativo
                    <ArrowUpRight className="w-3.5 h-3.5" />
                  </Link>
                </li>
              </ul>
            </div>
          </div>

          <div className="pt-6 flex flex-col sm:flex-row items-center justify-between gap-4 text-[11px] text-[#FAF7F2]/65">
            <span>
              © 2026 {DMGO_AGENCY_CONTACT.brand} ({DMGO_AGENCY_CONTACT.socialHandle}) · Viajes Perú
              Premium · WhatsApp: {DMGO_AGENCY_CONTACT.phones[0]} / {DMGO_AGENCY_CONTACT.phones[1]}
            </span>
            <span>Ayacucho (Huamanga) · Cusco · Arequipa · Lima · Zona Horaria America/Lima</span>
          </div>
        </div>
      </footer>
    </div>
  );
};
