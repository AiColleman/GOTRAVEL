import React, { useEffect, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  ArrowRight,
  ArrowUpRight,
  Bus,
  Calendar,
  Compass,
  CreditCard,
  Hotel,
  Layers,
  MapPin,
  Search,
  ShieldCheck,
  Star,
  Users,
} from 'lucide-react';
import { catalogApi, hotelsApi, mobilityApi } from '../api/services';
import { todayLimaIso } from '../lib/format';
import {
  asCatalogSummary,
  DMGO_AGENCY_CONTACT,
  EDITORIAL_DESTINATIONS,
  mergeWithOfficialDmGoHotels,
  PERU_ASSETS,
  SHOWCASE_HOTELS,
  SHOWCASE_MOBILITY,
  SHOWCASE_PACKAGES,
  SHOWCASE_TOURS,
} from '../lib/peruCatalog';
import type { CatalogOfferDto, HotelPublicItemDto, MobilityPublicItemDto } from '../types/api';
import {
  ExperienceCard,
  HotelEditorialCard,
  PeruPhoto,
} from '../components/ui/EditorialPrimitives';

const HERO_SCENES = [
  {
    id: 'cusco',
    title: 'Machu Picchu & Valle Sagrado',
    region: 'Cusco · 2,430 m s. n. m.',
    image: PERU_ASSETS.peruHero,
  },
  {
    id: 'ayacucho',
    title: 'Huamanga Virreinal & Rutas Wari',
    region: 'Ayacucho · 2,761 m s. n. m.',
    image: PERU_ASSETS.ayacucho,
  },
  {
    id: 'arequipa',
    title: 'Andenerías del Valle del Colca',
    region: 'Arequipa · 3,635 m s. n. m.',
    image: PERU_ASSETS.colca,
  },
  {
    id: 'lima',
    title: 'Barranco & Costa Gastronómica',
    region: 'Lima · Océano Pacífico',
    image: PERU_ASSETS.lima,
  },
];

export const HomePage: React.FC = () => {
  const navigate = useNavigate();

  const [sceneIdx, setSceneIdx] = useState(0);
  const [heroPaused, setHeroPaused] = useState(false);
  const [searchSection, setSearchSection] = useState<'tours' | 'paquetes'>('tours');
  const [destination, setDestination] = useState('');
  const [startDate, setStartDate] = useState('');
  const [maxDuration, setMaxDuration] = useState('');
  const [priceMax, setPriceMax] = useState('');

  const [featuredTours, setFeaturedTours] = useState<CatalogOfferDto[]>(() =>
    SHOWCASE_TOURS.slice(0, 3).map(asCatalogSummary)
  );
  const [featuredPackages, setFeaturedPackages] = useState<CatalogOfferDto[]>(() =>
    SHOWCASE_PACKAGES.slice(0, 3).map(asCatalogSummary)
  );
  const [hotels, setHotels] = useState<HotelPublicItemDto[]>(SHOWCASE_HOTELS);
  const [mobility, setMobility] = useState<MobilityPublicItemDto[]>(SHOWCASE_MOBILITY);

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const [toursRes, pkgsRes, hotelsRes, mobRes] = await Promise.all([
          catalogApi.list('tours', { page: 1, pageSize: 3 }),
          catalogApi.list('packages', { page: 1, pageSize: 3 }),
          hotelsApi.listPublic(),
          mobilityApi.listPublic(),
        ]);
        if (!active) return;
        if (toursRes.items.length > 0) setFeaturedTours(toursRes.items.slice(0, 3));
        if (pkgsRes.items.length > 0) setFeaturedPackages(pkgsRes.items.slice(0, 3));
        setHotels(mergeWithOfficialDmGoHotels(hotelsRes.items));
        if (mobRes.items.length > 0) setMobility(mobRes.items.slice(0, 3));
      } catch {
        // Mantiene el catálogo editorial curado si la API local está apagada
      }
    })();
    return () => {
      active = false;
    };
  }, []);

  useEffect(() => {
    if (heroPaused) return;
    if (
      typeof window !== 'undefined' &&
      typeof window.matchMedia === 'function' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches
    ) {
      return;
    }
    const timer = window.setInterval(() => {
      setSceneIdx((prev) => (prev + 1) % HERO_SCENES.length);
    }, 6500);
    return () => window.clearInterval(timer);
  }, [heroPaused]);

  const currentScene = HERO_SCENES[sceneIdx]!;

  const handleSearch = (e: React.FormEvent) => {
    e.preventDefault();
    const qs = new URLSearchParams();
    if (destination) qs.set('destination', destination);
    if (startDate) qs.set('startDate', startDate);
    if (maxDuration) qs.set('durationMax', maxDuration);
    if (priceMax) qs.set('priceMax', priceMax);
    const query = qs.toString();
    navigate(query ? `/${searchSection}?${query}` : `/${searchSection}`);
  };

  return (
    <div>
      {/* ================= HERO EDITORIAL ASIMÉTRICO (OPTIMIZADO ABOVE-THE-FOLD) ================= */}
      <section className="relative overflow-hidden border-b border-[#E5DDD0] editorial-grain">
        <div className="max-w-7xl mx-auto px-4 sm:px-8 pt-7 pb-12 lg:pt-10 lg:pb-16 grid grid-cols-1 lg:grid-cols-12 gap-8 lg:gap-12 items-center">
          {/* Columna Editorial */}
          <div className="lg:col-span-6 space-y-6">
            <h1 className="font-editorial text-4xl sm:text-5xl lg:text-[56px] leading-[1.04] font-medium text-[#12232E]">
              El viaje empieza por un lugar que{' '}
              <em className="italic font-normal text-[#B84A27]">te conmueve.</em>
            </h1>

            <p className="text-sm sm:text-[15px] text-[#4A5961] leading-relaxed max-w-xl">
              Recorridos de autor por Cusco, Ayacucho, Arequipa y Lima. Combina tu experiencia
              turística y casonas boutique aliadas en una sola reserva con disponibilidad e importe
              oficial garantizados en Soles.
            </p>

            <div className="flex flex-wrap items-center gap-3">
              <Link
                to="/tours"
                className="inline-flex items-center gap-2 px-5 py-3 rounded-xl bg-[#B84A27] hover:bg-[#943618] text-white text-sm font-semibold shadow-xs transition-colors"
              >
                Explorar Tours
                <ArrowRight className="w-4 h-4" />
              </Link>
              <Link
                to="/paquetes"
                className="inline-flex items-center gap-2 px-5 py-3 rounded-xl border border-[#D2C6B4] bg-[#FFFCF8] hover:border-[#12232E] text-[#12232E] text-sm font-semibold transition-colors"
              >
                Paquetes Multidía
                <ArrowUpRight className="w-4 h-4 text-[#B84A27]" />
              </Link>
            </div>

            {/* Franja de Respaldo Operativo (sin desborde en móvil) */}
            <div className="pt-5 border-t border-[#E2D8C8] grid grid-cols-1 sm:grid-cols-3 gap-3.5 sm:gap-4 max-w-xl">
              <div className="flex items-start gap-2.5">
                <span className="w-8 h-8 rounded-lg bg-[#FBF4E4] border border-[#E8D2A0] text-[#943618] flex items-center justify-center shrink-0 mt-0.5">
                  <Star className="w-4 h-4 fill-current" />
                </span>
                <div className="min-w-0">
                  <p className="text-xs font-bold text-[#12232E] tabular-nums">4.9 / 5 verificado</p>
                  <p className="text-[11px] text-[#5C6B73] leading-snug">
                    +1,200 viajeros atendidos
                  </p>
                </div>
              </div>

              <div className="flex items-start gap-2.5">
                <span className="w-8 h-8 rounded-lg bg-[#F7EAE4] border border-[#E5C5B8] text-[#B84A27] flex items-center justify-center shrink-0 mt-0.5">
                  <ShieldCheck className="w-4 h-4" />
                </span>
                <div className="min-w-0">
                  <p className="text-xs font-bold text-[#12232E]">100% en Soles (PEN)</p>
                  <p className="text-[11px] text-[#5C6B73] leading-snug">
                    Tarifa fija sin cargos ocultos
                  </p>
                </div>
              </div>

              <div className="flex items-start gap-2.5">
                <span className="w-8 h-8 rounded-lg bg-[#E7F3EE] border border-[#B6DEC9] text-[#15523F] flex items-center justify-center shrink-0 mt-0.5">
                  <CreditCard className="w-4 h-4" />
                </span>
                <div className="min-w-0">
                  <p className="text-xs font-bold text-[#12232E]">Tarjeta y Yape</p>
                  <p className="text-[11px] text-[#5C6B73] leading-snug">
                    Confirmación inmediata
                  </p>
                </div>
              </div>
            </div>
          </div>

          {/* Columna Fotográfica Interactiva con Cross-Fade Precargado */}
          <div className="lg:col-span-6">
            <div
              onMouseEnter={() => setHeroPaused(true)}
              onMouseLeave={() => setHeroPaused(false)}
              onFocus={() => setHeroPaused(true)}
              onBlur={() => setHeroPaused(false)}
              className="relative rounded-2xl overflow-hidden border border-[#D8CCBA] shadow-[0_22px_48px_-20px_rgba(18,35,46,0.28)] h-[340px] sm:h-[395px] lg:h-[420px] bg-[#12232E] group"
            >
              {HERO_SCENES.map((scene, idx) => (
                <PeruPhoto
                  key={scene.id}
                  src={scene.image}
                  alt={scene.title}
                  category="tour"
                  seedIndex={idx}
                  hintText={`${scene.id} ${scene.title}`}
                  loading={idx === 0 ? 'eager' : 'lazy'}
                  className={`absolute inset-0 w-full h-full object-cover transition-all duration-700 ${
                    idx === sceneIdx
                      ? 'opacity-100 scale-100 group-hover:scale-[1.02]'
                      : 'opacity-0 scale-[1.03] pointer-events-none'
                  }`}
                />
              ))}
              <div className="absolute inset-0 bg-gradient-to-t from-[#0B1720]/88 via-[#0B1720]/22 to-transparent pointer-events-none" />

              <div className="absolute top-4 left-4 right-4 flex items-center justify-between gap-2 z-10">
                <span className="hidden sm:inline-flex px-3 py-1.5 rounded-full bg-[#12232E]/82 backdrop-blur-md border border-white/15 text-[11px] font-semibold text-[#FAF7F2] items-center gap-1.5">
                  <MapPin className="w-3 h-3 text-[#C89B54]" />
                  {currentScene.region}
                </span>

                <Link
                  to={`/tours?destination=${encodeURIComponent(
                    currentScene.id.charAt(0).toUpperCase() + currentScene.id.slice(1)
                  )}`}
                  className="ml-auto px-3.5 py-1.5 rounded-full bg-[#FFFCF8]/95 hover:bg-white text-[#12232E] text-[11px] font-bold inline-flex items-center gap-1 shadow-xs transition-colors whitespace-nowrap"
                >
                  Ver rutas en {currentScene.id.charAt(0).toUpperCase() + currentScene.id.slice(1)}
                  <ArrowUpRight className="w-3.5 h-3.5 text-[#B84A27]" />
                </Link>
              </div>

              <div className="absolute bottom-4 sm:bottom-5 left-4 sm:left-5 right-4 sm:right-5 z-10 flex flex-col sm:flex-row sm:items-end justify-between gap-3.5">
                <div className="text-[#FAF7F2]">
                  <span className="sm:hidden inline-flex items-center gap-1 text-[11px] text-[#C89B54] font-semibold">
                    <MapPin className="w-3 h-3" />
                    {currentScene.region}
                  </span>
                  <h2 className="font-editorial text-2xl sm:text-3xl font-medium mt-0.5 leading-tight">
                    {currentScene.title}
                  </h2>
                </div>

                {/* Selector de Escenas Peruanas */}
                <div
                  role="group"
                  aria-label="Seleccionar región destacada"
                  className="inline-flex items-center gap-1 bg-[#0B1720]/75 backdrop-blur-md p-1 rounded-full border border-white/15 self-start sm:self-auto"
                >
                  {HERO_SCENES.map((sc, idx) => (
                    <button
                      key={sc.id}
                      type="button"
                      aria-pressed={sceneIdx === idx}
                      onClick={() => setSceneIdx(idx)}
                      className={`px-2.5 sm:px-3 py-1 rounded-full text-[11px] font-semibold transition-colors cursor-pointer ${
                        sceneIdx === idx
                          ? 'bg-[#B84A27] text-white'
                          : 'text-[#FAF7F2]/80 hover:text-white'
                      }`}
                    >
                      {sc.id.charAt(0).toUpperCase() + sc.id.slice(1)}
                    </button>
                  ))}
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ================= BUSCADOR FLOTANTE VISIBLE ABOVE-THE-FOLD ================= */}
      <section aria-label="Buscador de rutas turísticas" className="relative z-20 -mt-7 px-4 sm:px-8">
        <div className="max-w-7xl mx-auto rounded-2xl border border-[#D8CCBA] bg-[#FFFCF8] shadow-[0_20px_44px_-20px_rgba(18,35,46,0.2)] p-4 sm:p-5">
          <form
            onSubmit={handleSearch}
            className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-12 gap-4 items-end"
          >
            <div className="lg:col-span-2">
              <label
                htmlFor="home-search-section"
                className="block text-[11px] font-bold text-[#4A5961] mb-1.5"
              >
                Modalidad
              </label>
              <select
                id="home-search-section"
                aria-label="Sección turística"
                value={searchSection}
                onChange={(e) => setSearchSection(e.target.value as 'tours' | 'paquetes')}
                className="w-full h-11 px-3.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs font-semibold text-[#12232E]"
              >
                <option value="tours">Tours Turísticos</option>
                <option value="paquetes">Paquetes Turísticos</option>
              </select>
            </div>

            <div className="lg:col-span-3">
              <label
                htmlFor="home-search-destination"
                className="block text-[11px] font-bold text-[#4A5961] mb-1.5"
              >
                Destino en Perú
              </label>
              <div className="relative">
                <MapPin className="w-4 h-4 text-[#B84A27] absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none" />
                <select
                  id="home-search-destination"
                  aria-label="Destino"
                  value={destination}
                  onChange={(e) => setDestination(e.target.value)}
                  className="w-full h-11 pl-10 pr-3 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs font-semibold text-[#12232E]"
                >
                  <option value="">Todos los destinos (Cusco, Ayacucho...)</option>
                  <option value="Cusco">Cusco &amp; Valle Sagrado</option>
                  <option value="Ayacucho">Ayacucho &amp; Huamanga</option>
                  <option value="Arequipa">Arequipa &amp; Colca</option>
                  <option value="Lima">Lima Gastronómica</option>
                </select>
              </div>
            </div>

            <div className="lg:col-span-2">
              <label
                htmlFor="home-search-date"
                className="block text-[11px] font-bold text-[#4A5961] mb-1.5"
              >
                Salida desde
              </label>
              <div className="relative">
                <Calendar className="w-4 h-4 text-[#B84A27] absolute left-3.5 top-1/2 -translate-y-1/2 pointer-events-none" />
                <input
                  id="home-search-date"
                  type="date"
                  aria-label="Fecha desde"
                  min={todayLimaIso()}
                  value={startDate}
                  onChange={(e) => setStartDate(e.target.value)}
                  className="w-full h-11 pl-10 pr-3 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs font-semibold text-[#12232E]"
                />
              </div>
            </div>

            <div className="lg:col-span-2">
              <label
                htmlFor="home-search-duration"
                className="block text-[11px] font-bold text-[#4A5961] mb-1.5"
              >
                Duración máx.
              </label>
              <select
                id="home-search-duration"
                aria-label="Duración máxima"
                value={maxDuration}
                onChange={(e) => setMaxDuration(e.target.value)}
                className="w-full h-11 px-3.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs font-semibold text-[#12232E]"
              >
                <option value="">Cualquier duración</option>
                <option value="1">Full Day (1 día)</option>
                <option value="2">Hasta 2 días</option>
                <option value="4">Hasta 4 días</option>
              </select>
            </div>

            <div className="lg:col-span-1">
              <label
                htmlFor="home-search-price"
                className="block text-[11px] font-bold text-[#4A5961] mb-1.5"
              >
                Tope PEN
              </label>
              <input
                id="home-search-price"
                type="number"
                min={50}
                step={50}
                placeholder="S/ 800"
                value={priceMax}
                onChange={(e) => setPriceMax(e.target.value)}
                className="w-full h-11 px-3 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs font-semibold text-[#12232E] tabular-nums"
              />
            </div>

            <div className="lg:col-span-2">
              <button
                type="submit"
                className="w-full h-11 px-5 rounded-xl bg-[#12232E] hover:bg-[#B84A27] text-white text-xs font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer shadow-xs"
              >
                <Search className="w-4 h-4" />
                Buscar rutas
              </button>
            </div>
          </form>

          {/* Sugerencias rápidas de inspiración */}
          <div className="mt-4 pt-3.5 border-t border-[#EFE8DC] flex flex-wrap items-center gap-2 text-[11px]">
            <span className="font-semibold text-[#5C6B73]">Búsquedas frecuentes:</span>
            {[
              { label: 'Aguas Turquesas (Ayacucho)', to: '/tours?destination=Ayacucho' },
              { label: 'Machu Picchu & Valle Sagrado', to: '/paquetes?destination=Cusco' },
              { label: 'Valle del Colca', to: '/tours?destination=Arequipa' },
              { label: 'Rutas Full Day', to: '/tours?durationMax=1' },
            ].map((chip) => (
              <Link
                key={chip.label}
                to={chip.to}
                className="px-2.5 py-1 rounded-full bg-[#FAF7F2] hover:bg-[#F7EAE4] border border-[#E5DDD0] hover:border-[#B84A27]/40 text-[#12232E] hover:text-[#B84A27] font-medium transition-colors"
              >
                {chip.label}
              </Link>
            ))}
          </div>
        </div>
      </section>

      {/* ================= BENTO EDITORIAL DE REGIONES PERUANAS ================= */}
      <section className="max-w-7xl mx-auto px-4 sm:px-8 pt-16 pb-16 sm:pt-20 sm:pb-20 space-y-8">
        <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
          <div className="space-y-2">
            <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#12232E]">
              Cuatro maneras de encontrarte con el Perú
            </h2>
            <p className="text-xs sm:text-sm text-[#5C6B73] max-w-xl">
              Explora nuestras rutas activas por región y descubre circuitos diseñados según altitud,
              ritmo de viaje y temporada.
            </p>
          </div>
          <div className="flex items-center gap-4">
            <Link
              to="/tours"
              className="inline-flex items-center gap-1 text-xs font-bold text-[#B84A27] hover:underline"
            >
              Tours Turísticos
              <ArrowUpRight className="w-4 h-4" />
            </Link>
            <Link
              to="/paquetes"
              className="inline-flex items-center gap-1 text-xs font-bold text-[#12232E] hover:underline"
            >
              Paquetes Turísticos
              <ArrowUpRight className="w-4 h-4" />
            </Link>
          </div>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-4 md:grid-rows-2 gap-4 md:h-[470px]">
          {EDITORIAL_DESTINATIONS.map((dest, index) => (
            <Link
              key={dest.name}
              to={`/tours?destination=${encodeURIComponent(dest.name)}`}
              className={`group relative rounded-2xl overflow-hidden bg-[#12232E] min-h-[220px] ${
                index === 0
                  ? 'md:col-span-2 md:row-span-2'
                  : index === 3
                    ? 'md:col-span-2'
                    : ''
              }`}
            >
              <PeruPhoto
                src={dest.image}
                alt={dest.name}
                category="tour"
                seedIndex={index}
                hintText={dest.name}
                loading="eager"
                className="w-full h-full object-cover transition-transform duration-700 group-hover:scale-105"
              />
              <div className="absolute inset-0 bg-gradient-to-t from-[#0B1720]/88 via-[#0B1720]/20 to-transparent" />

              <div className="absolute bottom-5 left-5 right-5 flex items-end justify-between gap-3 text-[#FAF7F2]">
                <div>
                  <span className="text-[11px] font-semibold text-[#C89B54]">
                    {dest.region}
                  </span>
                  <h3 className="font-editorial text-2xl sm:text-3xl font-medium mt-0.5">
                    {dest.name}
                  </h3>
                  <p className="text-xs text-[#FAF7F2]/85 mt-1">{dest.tagline}</p>
                </div>
                <span className="w-9 h-9 rounded-full bg-white/15 backdrop-blur-sm flex items-center justify-center group-hover:bg-[#B84A27] transition-colors shrink-0">
                  <ArrowUpRight className="w-4 h-4" />
                </span>
              </div>
            </Link>
          ))}
        </div>
      </section>

      {/* ================= SECCIÓN 1: TOURS TURÍSTICOS ================= */}
      <section className="bg-[#F3EDE2]/65 border-t border-[#E5DDD0] py-16 sm:py-20">
        <div className="max-w-7xl mx-auto px-4 sm:px-8 space-y-8">
          <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
            <div className="space-y-2">
              <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#12232E]">
                Tours Turísticos
              </h2>
              <p className="text-xs sm:text-sm text-[#5C6B73] max-w-2xl">
                Recorridos guiados de día completo y rutas temáticas verificadas con cupos reales y
                tarifas oficiales en Soles Peruanos (PEN).
              </p>
            </div>

            <Link
              to="/tours"
              className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-[#12232E] text-white hover:bg-[#B84A27] text-xs font-semibold transition-colors self-start sm:self-auto"
            >
              Ver todos los Tours Turísticos
              <ArrowUpRight className="w-4 h-4" />
            </Link>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
            {featuredTours.map((offer, idx) => (
              <ExperienceCard key={offer.id} offer={offer} seedIndex={idx} />
            ))}
          </div>
        </div>
      </section>

      {/* ================= SECCIÓN 2: PAQUETES TURÍSTICOS ================= */}
      <section className="bg-[#FAF7F2] border-y border-[#E5DDD0] py-16 sm:py-20">
        <div className="max-w-7xl mx-auto px-4 sm:px-8 space-y-8">
          <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
            <div className="space-y-2">
              <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#12232E]">
                Paquetes Turísticos
              </h2>
              <p className="text-xs sm:text-sm text-[#5C6B73] max-w-2xl">
                Programas integrales de varios días diseñados con pausa, listos para combinar con
                casonas boutique aliadas en la misma reserva transaccional.
              </p>
            </div>

            <Link
              to="/paquetes"
              className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-[#B84A27] text-white hover:bg-[#943618] text-xs font-semibold transition-colors self-start sm:self-auto"
            >
              Ver todos los Paquetes Turísticos
              <ArrowUpRight className="w-4 h-4" />
            </Link>
          </div>

          <div
            className={`grid grid-cols-1 md:grid-cols-2 ${
              featuredPackages.length === 2 ? 'lg:grid-cols-2 gap-6 lg:gap-8' : 'lg:grid-cols-3 gap-6'
            }`}
          >
            {featuredPackages.map((offer, idx) => (
              <ExperienceCard key={offer.id} offer={offer} seedIndex={idx + 3} />
            ))}
          </div>
        </div>
      </section>

      {/* ================= UNA SOLA INTENCIÓN DE VIAJE ================= */}
      <section className="max-w-7xl mx-auto px-4 sm:px-8 py-16 sm:py-20 space-y-8">
        <div className="max-w-2xl space-y-2">
          <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#12232E]">
            Del destino a la confirmación, en una sola reserva
          </h2>
          <p className="text-xs sm:text-sm text-[#5C6B73]">
            Tres pasos claros con disponibilidad verificada y tarifa oficial protegida de principio a
            fin.
          </p>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 border-y border-[#E5DDD0] divide-y md:divide-y-0 md:divide-x divide-[#E5DDD0]">
          {[
            {
              step: 'Paso 1',
              icon: Compass,
              title: 'Elige salida y viajeros',
              desc: 'Selecciona tu fecha programada en horario de Lima y verifica cupos reales al instante.',
            },
            {
              step: 'Paso 2',
              icon: Hotel,
              title: 'Suma hotel aliado opcional',
              desc: 'Agrega una habitación compatible cerca de la Plaza Mayor en la misma solicitud de viaje.',
            },
            {
              step: 'Paso 3',
              icon: Layers,
              title: 'Tarifa congelada y pago Culqi',
              desc: 'Garantizamos tu precio en Soles (PEN) durante 15 minutos mientras pagas con tarjeta o Yape.',
            },
          ].map(({ step, icon: Icon, title, desc }) => (
            <article key={step} className="py-8 md:px-8 first:md:pl-0 last:md:pr-0">
              <div className="flex items-center justify-between gap-3 mb-5">
                <div className="w-11 h-11 rounded-xl bg-[#F7EAE4] text-[#B84A27] flex items-center justify-center">
                  <Icon className="w-5 h-5" />
                </div>
                <span className="px-2.5 py-1 rounded-full bg-[#F3EDE2] text-[#4A5961] text-[11px] font-semibold">
                  {step}
                </span>
              </div>
              <h3 className="font-editorial text-2xl font-medium text-[#12232E]">{title}</h3>
              <p className="text-xs sm:text-sm text-[#5C6B73] leading-relaxed mt-2">{desc}</p>
            </article>
          ))}
        </div>

        <div className="hairline-card rounded-2xl p-6 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
          <div className="flex items-start gap-3.5">
            <ShieldCheck className="w-6 h-6 text-[#1B5E4A] shrink-0 mt-0.5" />
            <div>
              <h3 className="text-sm font-bold text-[#12232E]">
                Reserva segura y tarifas garantizadas desde el primer clic
              </h3>
              <p className="text-xs text-[#5C6B73] mt-0.5">
                Tu tarifa en Soles se mantiene fija durante tu reserva y recibes confirmación
                inmediata apenas completas tu pago con tarjeta o Yape.
              </p>
            </div>
          </div>
          <Link
            to="/politicas?section=terms"
            className="inline-flex items-center gap-1.5 text-xs font-bold text-[#B84A27] hover:underline shrink-0"
          >
            Ver condiciones de viaje
            <ArrowRight className="w-3.5 h-3.5" />
          </Link>
        </div>
      </section>

      {/* ================= CASONAS & HOTELES ALIADOS (SELECCIÓN DESTACADA + DIRECTORIO) ================= */}
      {hotels.length > 0 && (
        <section className="bg-[#FAF7F2] pb-16 sm:pb-20">
          <div className="max-w-7xl mx-auto px-4 sm:px-8 space-y-8">
            <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
              <div className="space-y-2">
                <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#12232E]">
                  Hoteles Aliados de DM GO TRAVEL en Huamanga
                </h2>
                <p className="text-xs sm:text-sm text-[#5C6B73] max-w-2xl">
                  Conoce nuestras {hotels.length} propiedades aliadas en torno a la Plaza Mayor de
                  Ayacucho ({DMGO_AGENCY_CONTACT.socialHandle}), listas para sumar a tu tour o
                  paquete turístico en una misma reserva.
                </p>
              </div>
              <Link
                to="/hoteles"
                className="inline-flex items-center gap-1.5 px-4 py-2.5 rounded-xl border border-[#B6DEC9] bg-[#E7F3EE]/70 hover:bg-[#1B5E4A] text-xs font-bold text-[#15523F] hover:text-white transition-colors self-start sm:self-auto shrink-0"
              >
                Ver los {hotels.length} hoteles aliados
                <ArrowUpRight className="w-4 h-4" />
              </Link>
            </div>

            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-6">
              {hotels.slice(0, 3).map((hotel, idx) => (
                <HotelEditorialCard key={hotel.id} hotel={hotel} seedIndex={idx} />
              ))}
            </div>

            {hotels.length > 3 && (
              <div className="hairline-card rounded-2xl p-5 flex flex-col lg:flex-row lg:items-center justify-between gap-4">
                <div className="space-y-2">
                  <p className="text-xs font-bold text-[#12232E]">
                    Más propiedades aliadas verificadas en el centro histórico de Ayacucho:
                  </p>
                  <div className="flex flex-wrap gap-2">
                    {hotels.slice(3).map((hotel) => (
                      <Link
                        key={hotel.id}
                        to={`/hoteles/${hotel.id}`}
                        className="px-3 py-1.5 rounded-full bg-[#FAF7F2] hover:bg-[#E7F3EE] border border-[#E5DDD0] hover:border-[#1B5E4A]/40 text-xs font-medium text-[#12232E] hover:text-[#15523F] transition-colors"
                      >
                        {hotel.name}
                      </Link>
                    ))}
                  </div>
                </div>

                <Link
                  to="/hoteles"
                  className="inline-flex items-center gap-1.5 text-xs font-bold text-[#1B5E4A] hover:underline shrink-0"
                >
                  Comparar tarifas y habitaciones ({hotels.length})
                  <ArrowRight className="w-3.5 h-3.5" />
                </Link>
              </div>
            )}
          </div>
        </section>
      )}

      {/* ================= RESEÑAS VERIFICADAS DE VIAJEROS (PRUEBA SOCIAL) ================= */}
      <section className="bg-[#F3EDE2]/60 border-t border-[#E5DDD0] py-16 sm:py-20">
        <div className="max-w-7xl mx-auto px-4 sm:px-8 space-y-8">
          <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
            <div className="space-y-2">
              <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#12232E]">
                Lo que cuentan quienes ya viajaron con nosotros
              </h2>
              <p className="text-xs sm:text-sm text-[#5C6B73]">
                Experiencias reales en ruta con calificación promedio de 4.9 sobre 5.
              </p>
            </div>
            <span className="inline-flex items-center gap-2 px-3.5 py-2 rounded-full bg-[#FFFCF8] border border-[#D8CCBA] text-xs font-semibold text-[#15523F] self-start sm:self-auto">
              <ShieldCheck className="w-4 h-4" />
              Reservas verificadas con comprobante oficial
            </span>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
            {[
              {
                quote:
                  'Reservamos el paquete Ayacucho Esencial sumando el Hotel Sumaq Plaza en una sola orden. Puntualidad impecable hacia las Aguas Turquesas de Millpu y cero cargos sorpresa.',
                author: 'Camila R. & Diego M.',
                origin: 'Viajeros desde Lima',
                route: 'Ayacucho Esencial 3D/2N + Hotel Aliado',
              },
              {
                quote:
                  'Pagué con Yape en segundos y recibí la confirmación al instante en mi correo. El guía en el Valle Sagrado y Machu Picchu conocía cada detalle histórico.',
                author: 'Fernando Alarcón',
                origin: 'Viajero desde Arequipa',
                route: 'Machu Picchu & Valle Sagrado',
              },
              {
                quote:
                  'Viajamos en familia con adultos mayores; las unidades Sprinter impecables y el hotel a media cuadra de la Plaza Mayor de Huamanga hicieron toda la diferencia.',
                author: 'Patricia Mendoza',
                origin: 'Viajera desde Trujillo',
                route: 'Ruta Wari, Quinua & Casonas de Huamanga',
              },
            ].map((rev) => (
              <article
                key={rev.author}
                className="hairline-card rounded-2xl p-6 flex flex-col justify-between space-y-5"
              >
                <div className="space-y-3">
                  <div className="flex items-center justify-between text-xs">
                    <span
                      role="img"
                      className="inline-flex items-center gap-1 text-[#B84A27]"
                      aria-label="5 de 5 estrellas"
                    >
                      {Array.from({ length: 5 }).map((_, starIdx) => (
                        <Star key={starIdx} className="w-3.5 h-3.5 fill-current" aria-hidden="true" />
                      ))}
                    </span>
                    <span className="px-2.5 py-0.5 rounded-full bg-[#E7F3EE] text-[#15523F] text-[10px] font-bold">
                      Viaje verificado
                    </span>
                  </div>
                  <p className="text-xs sm:text-sm text-[#12232E] leading-relaxed italic font-editorial">
                    “{rev.quote}”
                  </p>
                </div>

                <div className="pt-4 border-t border-[#E5DDD0]">
                  <p className="text-xs font-bold text-[#12232E]">{rev.author}</p>
                  <p className="text-[11px] text-[#5C6B73]">{rev.origin}</p>
                  <p className="text-[11px] font-semibold text-[#B84A27] mt-1">{rev.route}</p>
                </div>
              </article>
            ))}
          </div>
        </div>
      </section>

      {/* ================= MOVILIDAD INFORMATIVA ================= */}
      <section className="bg-[#12232E] text-[#FAF7F2] py-16 sm:py-20">
        <div className="max-w-7xl mx-auto px-4 sm:px-8 space-y-8">
          <div className="flex flex-col sm:flex-row sm:items-end justify-between gap-4">
            <div className="space-y-2">
              <h2 className="font-editorial text-3xl sm:text-5xl font-medium text-[#FAF7F2]">
                Flota turística propia y certificada
              </h2>
              <p className="text-xs sm:text-sm text-[#FAF7F2]/80 max-w-2xl">
                Unidades dedicadas exclusivamente a la operación de nuestros tours y paquetes
                (información técnica de referencia; no constituye alquiler vehicular independiente).
              </p>
            </div>
            <Link
              to="/movilidad"
              className="inline-flex items-center gap-1.5 text-xs font-bold text-[#C89B54] hover:text-white"
            >
              Conocer especificaciones de flota
              <ArrowUpRight className="w-4 h-4" />
            </Link>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
            {mobility.map((unit, idx) => (
              <article
                key={unit.id}
                className="rounded-2xl overflow-hidden bg-white/[0.06] border border-white/12 flex flex-col"
              >
                <div className="h-48 relative overflow-hidden bg-[#0B1720]">
                  <PeruPhoto
                    src={unit.image?.url}
                    alt={unit.name}
                    category="mobility"
                    seedIndex={idx}
                    className="w-full h-full object-cover"
                  />
                  <span className="absolute top-3 left-3 px-2.5 py-1 rounded-full bg-[#12232E]/90 text-[#C89B54] text-[10px] font-bold uppercase tracking-wider inline-flex items-center gap-1">
                    <Bus className="w-3 h-3" />
                    Uso Operativo en Tours
                  </span>
                </div>
                <div className="p-5 flex-1 flex flex-col">
                  <h3 className="font-editorial text-xl font-medium text-white">{unit.name}</h3>
                  <p className="text-xs text-[#FAF7F2]/78 leading-relaxed mt-2 flex-1">
                    {unit.description}
                  </p>
                  <div className="mt-4 pt-3 border-t border-white/12 flex items-center justify-between text-xs text-[#C89B54]">
                    <span className="inline-flex items-center gap-1.5 font-semibold">
                      <Users className="w-3.5 h-3.5" />
                      Capacidad: {unit.capacity} pasajeros
                    </span>
                    <span className="text-[11px] font-medium text-[#FAF7F2]/72">
                      Incluida en ruta
                    </span>
                  </div>
                </div>
              </article>
            ))}
          </div>
        </div>
      </section>
    </div>
  );
};
