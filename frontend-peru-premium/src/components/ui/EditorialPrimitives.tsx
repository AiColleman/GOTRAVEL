import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  AlertTriangle,
  ArrowUpRight,
  Check,
  ChevronLeft,
  ChevronRight,
  Clock,
  Compass,
  Download,
  Flame,
  Heart,
  Lock,
  MapPin,
  Maximize2,
  Mountain,
  Printer,
  QrCode,
  ShieldCheck,
  Sparkles,
  Star,
  X,
} from 'lucide-react';
import { useFavorites, type SavedTravelItem } from '../../context/FavoritesContext';
import {
  buildValidPdf14Bytes,
  formatLimaDate,
  formatLimaDateTime,
  formatPen,
  parseDecimal,
  triggerBrowserDownload,
} from '../../lib/format';
import {
  DMGO_AGENCY_CONTACT,
  EDITORIAL_SVG_PLACEHOLDER,
  extractHotelEditorialMeta,
  inferDestination,
  PERU_ASSETS,
  resolveMediaUrl,
} from '../../lib/peruCatalog';
import { encodeIsoQrCode } from '../../lib/qrCode';
import { useTrendingEntry } from '../../lib/useTrendingCatalog';
import { reservationsApi } from '../../api/services';
import type {
  CatalogOfferDto,
  HotelPublicItemDto,
  ReservationDto,
  ReservationVoucherDto,
} from '../../types/api';

export const BrandLogo: React.FC<{ inverse?: boolean }> = ({ inverse = false }) => (
  <span className="inline-flex items-center gap-3 select-none group shrink-0">
    <span
      className={`w-10 h-11 rounded-lg border flex flex-col items-center justify-center shrink-0 transition-colors ${inverse
        ? 'border-[#C89B54]/50 bg-white/5 text-[#C89B54]'
        : 'border-[#B84A27]/35 bg-[#F7EAE4]/70 text-[#B84A27] group-hover:bg-[#B84A27] group-hover:text-white'
        }`}
    >
      <Mountain className="w-5 h-5 stroke-[1.7]" />
    </span>
    <span className="flex flex-col leading-none whitespace-nowrap">
      <span
        className={`text-[18px] font-bold tracking-tight ${inverse ? 'text-[#FAF7F2]' : 'text-[#12232E]'
          }`}
      >
        DMGO<span className={inverse ? 'text-[#C89B54]' : 'text-[#B84A27]'}>TRAVEL</span>
      </span>
      <span
        className={`text-[9px] font-semibold uppercase tracking-[0.2em] mt-1.5 whitespace-nowrap ${inverse ? 'text-[#FAF7F2]/65' : 'text-[#5C6B73]'
          }`}
      >
        Viajes Perú Premium
      </span>
    </span>
  </span>
);

export const GoogleMark: React.FC<{ className?: string }> = ({ className = 'w-4 h-4' }) => (
  <svg viewBox="0 0 24 24" aria-hidden="true" className={`${className} shrink-0`}>
    <path
      fill="#B84A27"
      d="M21.35 11.1H12v2.92h5.36c-.25 1.38-1.02 2.55-2.18 3.33v2.76h3.53c2.07-1.9 3.26-4.7 3.26-8.06 0-.65-.06-1.3-.18-1.95Z"
    />
    <path
      fill="#1B5E4A"
      d="M12 22c2.97 0 5.46-.98 7.28-2.66l-3.53-2.76c-.98.66-2.24 1.06-3.75 1.06-2.88 0-5.32-1.94-6.19-4.55H2.16v2.85A10.99 10.99 0 0 0 12 22Z"
    />
    <path
      fill="#C89B54"
      d="M5.81 13.09A6.6 6.6 0 0 1 5.47 11c0-.73.13-1.43.34-2.09V6.06H2.16A10.99 10.99 0 0 0 1 11c0 1.77.42 3.45 1.16 4.94l3.65-2.85Z"
    />
    <path
      fill="#12232E"
      d="M12 4.36c1.62 0 3.07.56 4.21 1.65l3.15-3.15C17.45 1.09 14.97 0 12 0A10.99 10.99 0 0 0 2.16 6.06l3.65 2.85C6.68 6.3 9.12 4.36 12 4.36Z"
    />
  </svg>
);

export const PeruPhoto: React.FC<{
  src?: string | null;
  alt: string;
  category?: 'tour' | 'package' | 'hotel' | 'room' | 'mobility';
  seedIndex?: number;
  hintText?: string;
  loading?: 'lazy' | 'eager';
  className?: string;
}> = ({
  src,
  alt,
  category = 'tour',
  seedIndex = 0,
  hintText = '',
  loading = 'lazy',
  className = '',
}) => {
    const effectiveHint = hintText || alt;
    const primarySrc = resolveMediaUrl(src, category, seedIndex, effectiveHint);
    const fallbackPhotoSrc = resolveMediaUrl(null, category, seedIndex, effectiveHint);
    const secondarySrc = primarySrc !== fallbackPhotoSrc ? fallbackPhotoSrc : PERU_ASSETS.peruHero;
    const [stage, setStage] = useState<0 | 1 | 2>(0);

    useEffect(() => {
      setStage(0);
    }, [src, category, seedIndex, effectiveHint]);

    const activeSrc =
      stage === 0 ? primarySrc : stage === 1 ? secondarySrc : EDITORIAL_SVG_PLACEHOLDER;

    const advanceFallback = () => {
      setStage((prev) => (prev < 2 ? ((prev + 1) as 1 | 2) : 2));
    };

    return (
      <img
        src={activeSrc}
        alt={alt}
        loading={loading}
        decoding="async"
        onError={advanceFallback}
        className={className}
      />
    );
  };

const STATUS_MAP: Record<string, { label: string; style: string }> = {
  pending: {
    label: 'Pendiente de Pago',
    style: 'bg-[#FBF4E4] text-[#855814] border-[#E8D2A0]',
  },
  confirmed: {
    label: 'Confirmada',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
  completed: {
    label: 'Completada',
    style: 'bg-[#EBF1F6] text-[#1D4663] border-[#C3D6E6]',
  },
  cancelled: {
    label: 'Cancelada',
    style: 'bg-[#FBECE9] text-[#8E2B17] border-[#EABCB3]',
  },
  approved: {
    label: 'Pago Aprobado',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
  succeeded: {
    label: 'Pagado',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
  unknown: {
    label: 'En Verificación Culqi',
    style: 'bg-[#FBF4E4] text-[#855814] border-[#E8D2A0]',
  },
  rejected: {
    label: 'Rechazado',
    style: 'bg-[#FBECE9] text-[#8E2B17] border-[#EABCB3]',
  },
  failed: {
    label: 'Fallido',
    style: 'bg-[#FBECE9] text-[#8E2B17] border-[#EABCB3]',
  },
  active: {
    label: 'Activo',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
  inactive: {
    label: 'Inactivo',
    style: 'bg-[#F3EDE2] text-[#5C6B73] border-[#D2C6B4]',
  },
  closed: {
    label: 'Baja Lógica',
    style: 'bg-[#FBECE9] text-[#8E2B17] border-[#EABCB3]',
  },
  ready: {
    label: 'Listo',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
  not_requested: {
    label: 'PDF no solicitado',
    style: 'bg-[#F3EDE2] text-[#5C6B73] border-[#D2C6B4]',
  },
  accepted: {
    label: 'En preparación (202)',
    style: 'bg-[#FBF4E4] text-[#855814] border-[#E8D2A0]',
  },
  processing: {
    label: 'Procesando',
    style: 'bg-[#FBF4E4] text-[#855814] border-[#E8D2A0]',
  },
  open: {
    label: 'Abierto',
    style: 'bg-[#FBF4E4] text-[#855814] border-[#E8D2A0]',
  },
  authorized: {
    label: 'Autorizado (sin abono)',
    style: 'bg-[#EBF1F6] text-[#1D4663] border-[#C3D6E6]',
  },
  executed: {
    label: 'Devolución Ejecutada',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
  resolved: {
    label: 'Resuelto',
    style: 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]',
  },
};

export const StatusPill: React.FC<{ status: string; size?: 'sm' | 'md' }> = ({
  status,
  size = 'md',
}) => {
  const key = (status || '').toLowerCase();
  const entry = STATUS_MAP[key] ?? {
    label: status,
    style: 'bg-[#F3EDE2] text-[#12232E] border-[#D2C6B4]',
  };
  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full border font-semibold tracking-wide uppercase whitespace-nowrap ${size === 'sm' ? 'px-2.5 py-0.5 text-[10px]' : 'px-3 py-1 text-[10px]'
        } ${entry.style}`}
    >
      <span className="w-1.5 h-1.5 rounded-full bg-current opacity-80" />
      {entry.label}
    </span>
  );
};

export const CountdownPill: React.FC<{ deadlineIso: string; totalMinutes?: number }> = ({
  deadlineIso,
  totalMinutes = 15,
}) => {
  const [remainingSec, setRemainingSec] = useState<number>(() => {
    const diff = Math.floor((new Date(deadlineIso).getTime() - Date.now()) / 1000);
    return Math.max(0, diff);
  });

  useEffect(() => {
    const update = () => {
      if (typeof document !== 'undefined' && document.visibilityState === 'hidden') return;
      const diff = Math.floor((new Date(deadlineIso).getTime() - Date.now()) / 1000);
      setRemainingSec(Math.max(0, diff));
    };
    update();
    const id = window.setInterval(update, 1000);
    const onVis = () => {
      if (document.visibilityState === 'visible') update();
    };
    document.addEventListener('visibilitychange', onVis);
    return () => {
      window.clearInterval(id);
      document.removeEventListener('visibilitychange', onVis);
    };
  }, [deadlineIso]);

  const mins = String(Math.floor(remainingSec / 60)).padStart(2, '0');
  const secs = String(remainingSec % 60).padStart(2, '0');
  const expired = remainingSec <= 0;
  const urgent = !expired && remainingSec <= 180;
  const totalSec = Math.max(60, totalMinutes * 60);
  const progress = expired ? 0 : Math.min(1, remainingSec / totalSec);
  const radius = 6.5;
  const circumference = 2 * Math.PI * radius;
  const dashOffset = circumference * (1 - progress);

  return (
    <span
      className={`inline-flex items-center gap-2 px-3 py-1.5 rounded-full border font-mono text-xs font-bold tabular-nums whitespace-nowrap shadow-xs ${
        expired
          ? 'bg-[#FBECE9] border-[#EABCB3] text-[#8E2B17]'
          : urgent
            ? 'bg-[#943618] border-[#B84A27] text-[#FFFCF8] animate-urgent-halo'
            : 'bg-[#12232E] border-[#263D4D] text-[#FFFCF8]'
      }`}
    >
      {expired ? (
        <AlertTriangle className="w-3.5 h-3.5 shrink-0" />
      ) : (
        <svg className="w-4 h-4 -rotate-90 shrink-0" viewBox="0 0 16 16" aria-hidden="true">
          <circle
            cx="8"
            cy="8"
            r={radius}
            fill="none"
            stroke="rgba(255,252,248,0.22)"
            strokeWidth="2"
          />
          <circle
            cx="8"
            cy="8"
            r={radius}
            fill="none"
            stroke={urgent ? '#FFD2C2' : '#5CE0B2'}
            strokeWidth="2"
            strokeLinecap="round"
            strokeDasharray={circumference}
            strokeDashoffset={dashOffset}
            className="chronometer-ring"
          />
        </svg>
      )}
      {expired ? 'Plazo vencido' : `${mins}:${secs} restantes`}
    </span>
  );
};

export interface PaymentHoldChronometerProps {
  paymentDeadlineIso: string;
  validationDeadlineIso: string;
  totalFormatted: string;
  paymentDeadlineLabel: string;
  validationDeadlineLabel: string;
  isProcessing?: boolean;
}

export const PaymentHoldChronometer: React.FC<PaymentHoldChronometerProps> = ({
  paymentDeadlineIso,
  validationDeadlineIso,
  totalFormatted,
  paymentDeadlineLabel,
  validationDeadlineLabel,
  isProcessing = false,
}) => {
  const [nowMs, setNowMs] = useState<number>(() => Date.now());
  const [inspectedPhase, setInspectedPhase] = useState<'pay' | 'guard'>('pay');
  const [userSelectedTab, setUserSelectedTab] = useState(false);

  useEffect(() => {
    const tick = () => {
      if (typeof document !== 'undefined' && document.visibilityState === 'hidden') return;
      setNowMs(Date.now());
    };
    tick();
    const id = window.setInterval(tick, 1000);
    const onVis = () => {
      if (document.visibilityState === 'visible') tick();
    };
    document.addEventListener('visibilitychange', onVis);
    return () => {
      window.clearInterval(id);
      document.removeEventListener('visibilitychange', onVis);
    };
  }, [paymentDeadlineIso, validationDeadlineIso]);

  const payMs = new Date(paymentDeadlineIso).getTime();
  const valMs = new Date(validationDeadlineIso).getTime();
  const remainingPaySec = Number.isFinite(payMs)
    ? Math.max(0, Math.floor((payMs - nowMs) / 1000))
    : 0;
  const remainingGuardSec = Number.isFinite(valMs)
    ? Math.max(0, Math.floor((valMs - nowMs) / 1000))
    : 0;

  const livePhase: 'pay' | 'guard' | 'expired' =
    remainingPaySec > 0 ? 'pay' : remainingGuardSec > 0 ? 'guard' : 'expired';

  const activeTab: 'pay' | 'guard' = userSelectedTab
    ? inspectedPhase
    : livePhase === 'guard'
      ? 'guard'
      : 'pay';

  const displaySec = livePhase === 'pay' ? remainingPaySec : remainingGuardSec;
  const mins = String(Math.floor(displaySec / 60)).padStart(2, '0');
  const secs = String(displaySec % 60).padStart(2, '0');

  const isWarning = livePhase === 'pay' && remainingPaySec <= 300 && remainingPaySec > 120;
  const isUrgent = livePhase === 'pay' && remainingPaySec <= 120;

  const payFraction = livePhase === 'pay' ? Math.min(1, remainingPaySec / 900) : 0;
  const guardFraction =
    livePhase === 'pay'
      ? 1
      : livePhase === 'guard'
        ? Math.min(1, remainingGuardSec / 300)
        : 0;

  const dialProgress =
    livePhase === 'pay' ? payFraction : livePhase === 'guard' ? guardFraction : 0;
  const radius = 33;
  const circumference = 2 * Math.PI * radius;
  const dashOffset = circumference * (1 - dialProgress);

  const ringStroke = isProcessing
    ? '#5CE0B2'
    : livePhase === 'expired'
      ? '#E06D53'
      : isUrgent
        ? '#FF8A65'
        : isWarning || livePhase === 'guard'
          ? '#F0BC5E'
          : '#4AD9A6';

  const badgeConfig = isProcessing
    ? { label: 'Validando cobro', cls: 'bg-[#15523F] text-[#FFFCF8]' }
    : livePhase === 'expired'
      ? { label: 'Ventana vencida', cls: 'bg-[#8E2B17] text-[#FFFCF8]' }
      : livePhase === 'guard'
        ? { label: 'Guarda bancaria', cls: 'bg-[#DFAA4C] text-[#12232E]' }
        : isUrgent
          ? { label: 'Último tramo', cls: 'bg-[#943618] text-[#FFFCF8]' }
          : isWarning
            ? { label: 'Últimos minutos', cls: 'bg-[#DFAA4C] text-[#12232E]' }
            : { label: 'Cupos bloqueados', cls: 'bg-[#15523F] text-[#FFFCF8]' };

  return (
    <section
      aria-label="Tiempo garantizado para completar el pago"
      className={`rounded-2xl border p-4 sm:p-5 transition-colors ${
        livePhase === 'expired'
          ? 'bg-[#FBECE9]/75 border-[#EABCB3]'
          : isUrgent
            ? 'bg-[#FFF7F4] border-[#E2A593] animate-urgent-halo'
            : 'bg-[#FFFCF8] border-[#D8CCBA] shadow-[0_14px_34px_-18px_rgba(18,35,46,0.16)]'
      }`}
    >
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-5 items-stretch">
        {/* Módulo focal del cronómetro de alta visibilidad */}
        <div className="lg:col-span-5 rounded-2xl bg-[#12232E] text-[#FFFCF8] p-4 sm:p-5 flex items-center gap-4 justify-between">
          <div className="flex items-center gap-4 min-w-0">
            <div className="relative w-20 h-20 shrink-0 flex items-center justify-center">
              <svg
                className="w-20 h-20 -rotate-90"
                viewBox="0 0 80 80"
                aria-hidden="true"
              >
                <circle
                  cx="40"
                  cy="40"
                  r={radius}
                  fill="none"
                  stroke="rgba(255,252,248,0.14)"
                  strokeWidth="6"
                />
                <circle
                  cx="40"
                  cy="40"
                  r={radius}
                  fill="none"
                  stroke={ringStroke}
                  strokeWidth="6"
                  strokeLinecap="round"
                  strokeDasharray={circumference}
                  strokeDashoffset={dashOffset}
                  className="chronometer-ring"
                />
              </svg>
              <div className="absolute inset-0 flex items-center justify-center">
                {isProcessing || livePhase === 'guard' ? (
                  <Lock className="w-6 h-6 text-[#F0BC5E]" />
                ) : livePhase === 'expired' || isUrgent ? (
                  <AlertTriangle className="w-6 h-6 text-[#FF8A65]" />
                ) : (
                  <ShieldCheck className="w-6 h-6 text-[#4AD9A6]" />
                )}
              </div>
            </div>

            <div className="space-y-1 min-w-0">
              <span
                className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-[10px] font-bold uppercase tracking-wider ${badgeConfig.cls}`}
              >
                {badgeConfig.label}
              </span>

              <div
                className="font-mono text-3xl sm:text-4xl font-bold tracking-tight tabular-nums leading-none text-[#FFFCF8]"
                aria-label={
                  livePhase === 'expired'
                    ? 'Tiempo de pago agotado'
                    : `${Number(mins)} minutos restantes`
                }
              >
                {livePhase === 'expired' ? (
                  <span className="text-2xl sm:text-3xl">00:00</span>
                ) : (
                  <>
                    <span>{mins}</span>
                    <span className={isProcessing ? '' : 'animate-colon-tick'}>:</span>
                    <span>{secs}</span>
                  </>
                )}
              </div>

              <p className="text-[11px] text-[#FAF7F2]/85 leading-snug">
                {livePhase === 'pay'
                  ? 'Tiempo restante para iniciar tu pago'
                  : livePhase === 'guard'
                    ? 'Tolerancia exclusiva de validación bancaria'
                    : 'El bloqueo temporal de cupos concluyó'}
              </p>
            </div>
          </div>

          <div className="hidden sm:flex flex-col items-end justify-center text-right border-l border-white/14 pl-4 shrink-0">
            <span className="text-[10px] font-bold uppercase tracking-wider text-[#FAF7F2]/75">
              {livePhase === 'guard' ? 'Tolerancia' : 'Garantía'}
            </span>
            <span className="font-mono text-lg font-bold tabular-nums text-[#F0BC5E]">
              {Math.round(dialProgress * 100)}%
            </span>
            <span className="text-[10px] text-[#FAF7F2]/80 whitespace-nowrap">
              {livePhase === 'guard' ? 'Ventana +5 min' : '15m + 5m guarda'}
            </span>
          </div>
        </div>

        {/* Línea de tiempo interactiva de 2 fases (15 min + 5 min guarda) */}
        <div className="lg:col-span-7 flex flex-col justify-between gap-3.5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <p className="text-sm sm:text-base font-bold text-[#12232E]">
              Tus cupos y tarifa ({totalFormatted} PEN) están garantizados temporalmente
            </p>
            <span className="font-mono text-[11px] font-semibold px-2.5 py-1 rounded-lg bg-[#F3EDE2] border border-[#D2C6B4] text-[#12232E]">
              Límite pago: {paymentDeadlineLabel}
            </span>
          </div>

          {/* Barra de progreso segmentada proporcional (15 min + 5 min) */}
          <div className="space-y-2">
            <div className="h-3 rounded-full bg-[#EDE4D5] p-0.5 flex items-center gap-1" aria-hidden="true">
              <div className="flex-[3] h-full rounded-full bg-[#DFD3BF]/70 overflow-hidden">
                <div
                  className={`timeline-fill h-full w-full rounded-full ${
                    isUrgent
                      ? 'bg-[#B84A27]'
                      : isWarning
                        ? 'bg-[#C89B54]'
                        : 'bg-[#1B5E4A]'
                  }`}
                  style={{ transform: `scaleX(${payFraction})` }}
                />
              </div>
              <div className="flex-1 h-full rounded-full bg-[#DFD3BF]/70 overflow-hidden">
                <div
                  className="timeline-fill h-full w-full rounded-full bg-[#C89B54]"
                  style={{ transform: `scaleX(${guardFraction})` }}
                />
              </div>
            </div>

            <div
              role="group"
              aria-label="Explorar fases de garantía de pago"
              className="grid grid-cols-1 sm:grid-cols-2 gap-2"
            >
              <button
                type="button"
                aria-pressed={activeTab === 'pay'}
                onClick={() => {
                  setInspectedPhase('pay');
                  setUserSelectedTab(true);
                }}
                className={`px-3 py-2 rounded-xl border text-left transition-colors cursor-pointer flex items-center justify-between gap-2 ${
                  activeTab === 'pay'
                    ? 'bg-[#12232E] border-[#12232E] text-[#FFFCF8]'
                    : 'bg-[#FAF7F2] border-[#E5DDD0] hover:border-[#12232E]/40 text-[#12232E]'
                }`}
              >
                <span className="text-xs font-bold">15 min · Pago garantizado</span>
                <span
                  className={`font-mono text-[10px] px-2 py-0.5 rounded-full ${
                    activeTab === 'pay'
                      ? 'bg-white/15 text-[#FFFCF8]'
                      : 'bg-[#EDE4D5] text-[#12232E]'
                  }`}
                >
                  {livePhase === 'pay' ? 'Activa' : 'Concluida'}
                </span>
              </button>

              <button
                type="button"
                aria-pressed={activeTab === 'guard'}
                onClick={() => {
                  setInspectedPhase('guard');
                  setUserSelectedTab(true);
                }}
                className={`px-3 py-2 rounded-xl border text-left transition-colors cursor-pointer flex items-center justify-between gap-2 ${
                  activeTab === 'guard'
                    ? 'bg-[#12232E] border-[#12232E] text-[#FFFCF8]'
                    : 'bg-[#FAF7F2] border-[#E5DDD0] hover:border-[#12232E]/40 text-[#12232E]'
                }`}
              >
                <span className="text-xs font-bold">+5 min · Guarda bancaria</span>
                <span
                  className={`font-mono text-[10px] px-2 py-0.5 rounded-full ${
                    activeTab === 'guard'
                      ? 'bg-white/15 text-[#FFFCF8]'
                      : 'bg-[#EDE4D5] text-[#12232E]'
                  }`}
                >
                  Hasta 20 min
                </span>
              </button>
            </div>
          </div>

          {/* Detalle contextual interactivo de la fase elegida */}
          <div
            key={activeTab}
            className="animate-stage-swap rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] px-3.5 py-2.5 text-xs text-[#374852] leading-relaxed"
          >
            {activeTab === 'pay' ? (
              <p>
                Cuentas con <strong>15 minutos</strong> (hasta{' '}
                <span className="font-mono font-semibold text-[#12232E]">
                  {paymentDeadlineLabel}
                </span>
                ) para iniciar tu pago con Tarjeta o Yape manteniendo tus cupos reservados.
              </p>
            ) : (
              <p>
                Guarda adicional hasta <strong>20 min</strong> (
                <span className="font-mono font-semibold text-[#12232E]">
                  {validationDeadlineLabel}
                </span>
                ): si tu banco o Yape demora en confirmar un cobro ya iniciado, protegemos tu orden
                contra cargos duplicados.
              </p>
            )}
          </div>
        </div>
      </div>
    </section>
  );
};

export const BookingStepIndicator: React.FC<{ currentStep: 1 | 2 | 3 }> = ({ currentStep }) => {
  const steps: Array<{ step: 1 | 2 | 3; label: string; shortLabel: string; subtitle: string }> = [
    {
      step: 1,
      label: 'Configura tu viaje',
      shortLabel: 'Configura',
      subtitle: 'Fecha, viajeros y hotel opcional',
    },
    {
      step: 2,
      label: 'Pago seguro en Soles',
      shortLabel: 'Pago PEN',
      subtitle: 'Tarjeta o Yape vía Culqi',
    },
    {
      step: 3,
      label: 'Confirmación inmediata',
      shortLabel: 'Confirmación',
      subtitle: 'Comprobante oficial en tu correo',
    },
  ];

  return (
    <nav
      aria-label="Progreso de reserva"
      className="rounded-2xl border border-[#E2D8C8] bg-[#FFFCF8] px-3.5 py-2.5 sm:px-6 sm:py-3.5"
    >
      <ol className="grid grid-cols-3 gap-2 sm:gap-4">
        {steps.map((item) => {
          const isCompleted = item.step < currentStep;
          const isCurrent = item.step === currentStep;
          return (
            <li
              key={item.step}
              aria-current={isCurrent ? 'step' : undefined}
              className="flex items-center gap-2 sm:gap-3 min-w-0"
            >
              <span
                className={`w-6 h-6 sm:w-7 sm:h-7 rounded-full flex items-center justify-center text-[11px] font-bold shrink-0 transition-colors ${
                  isCompleted
                    ? 'bg-[#1B5E4A] text-white'
                    : isCurrent
                      ? 'bg-[#B84A27] text-white ring-3 ring-[#F7EAE4]'
                      : 'bg-[#F3EDE2] text-[#5C6B73]'
                }`}
              >
                {isCompleted ? <Check className="w-3.5 h-3.5" /> : item.step}
              </span>
              <div className="min-w-0">
                <p
                  className={`text-[11px] sm:text-xs font-bold truncate ${
                    isCurrent
                      ? 'text-[#12232E]'
                      : isCompleted
                        ? 'text-[#15523F]'
                        : 'text-[#5C6B73]'
                  }`}
                >
                  <span className="sm:hidden">{item.shortLabel}</span>
                  <span className="hidden sm:inline">{item.label}</span>
                </p>
                <p className="text-[11px] text-[#5C6B73] truncate hidden md:block">
                  {item.subtitle}
                </p>
              </div>
            </li>
          );
        })}
      </ol>
    </nav>
  );
};

export const CatalogCardSkeleton: React.FC = () => (
  <div
    aria-hidden="true"
    className="hairline-card rounded-2xl overflow-hidden flex flex-col h-full animate-pulse"
  >
    <div className="h-60 bg-[#EFE8DC]" />
    <div className="p-6 space-y-3.5 flex-1 flex flex-col">
      <div className="flex items-center justify-between">
        <div className="h-3 w-24 rounded-full bg-[#E5DDD0]" />
        <div className="h-3 w-20 rounded-full bg-[#E5DDD0]" />
      </div>
      <div className="h-6 w-4/5 rounded-lg bg-[#E5DDD0]" />
      <div className="h-3.5 w-full rounded bg-[#EFE8DC]" />
      <div className="h-3.5 w-2/3 rounded bg-[#EFE8DC] flex-1" />
      <div className="pt-4 border-t border-[#E5DDD0] flex items-end justify-between">
        <div className="space-y-1.5">
          <div className="h-2.5 w-28 rounded bg-[#EFE8DC]" />
          <div className="h-7 w-24 rounded-lg bg-[#E5DDD0]" />
        </div>
        <div className="w-10 h-10 rounded-full bg-[#EFE8DC]" />
      </div>
    </div>
  </div>
);

export const PaginationControls: React.FC<{
  page: number;
  pageSize: number;
  total: number;
  hasNext: boolean;
  onPageChange: (nextPage: number) => void;
}> = ({ page, pageSize, total, hasNext, onPageChange }) => {
  const totalPages = Math.max(1, Math.ceil(total / pageSize));
  if (total <= pageSize && page === 1 && !hasNext) return null;

  return (
    <div className="flex flex-wrap items-center justify-between gap-4 pt-6 border-t border-[#E5DDD0]">
      <span className="text-xs text-[#5C6B73]">
        Página <strong className="text-[#12232E]">{page}</strong> de{' '}
        <strong className="text-[#12232E]">{totalPages}</strong> · {total} registros
      </span>
      <div className="flex items-center gap-2">
        <button
          type="button"
          disabled={page <= 1}
          onClick={() => onPageChange(page - 1)}
          className="inline-flex items-center gap-1 px-3.5 py-2 rounded-lg border border-[#E5DDD0] bg-[#FFFCF8] text-xs font-semibold text-[#12232E] hover:border-[#B84A27] disabled:opacity-40 cursor-pointer"
        >
          <ChevronLeft className="w-3.5 h-3.5" />
          Anterior
        </button>
        <button
          type="button"
          disabled={!hasNext && page >= totalPages}
          onClick={() => onPageChange(page + 1)}
          className="inline-flex items-center gap-1 px-3.5 py-2 rounded-lg border border-[#E5DDD0] bg-[#FFFCF8] text-xs font-semibold text-[#12232E] hover:border-[#B84A27] disabled:opacity-40 cursor-pointer"
        >
          Siguiente
          <ChevronRight className="w-3.5 h-3.5" />
        </button>
      </div>
    </div>
  );
};

export const SectionEyebrow: React.FC<{ children: React.ReactNode; light?: boolean }> = ({
  children,
  light = false,
}) => (
  <span
    className={`inline-flex items-center gap-2 text-[10px] font-bold uppercase tracking-[0.2em] ${light ? 'text-[#C89B54]' : 'text-[#B84A27]'
      }`}
  >
    <Compass className="w-3.5 h-3.5" />
    {children}
  </span>
);

export const ExperienceCard: React.FC<{
  offer: CatalogOfferDto;
  seedIndex?: number;
  preferredStartDate?: string;
  trendingRank?: number | null;
}> = ({ offer, seedIndex = 0, preferredStartDate, trendingRank }) => {
  const { isSaved, toggleSaved } = useFavorites();
  const liveTrending = useTrendingEntry('offers', offer.id);
  const effectiveTrendingRank = trendingRank ?? liveTrending?.rank ?? null;
  const baseHref = offer.type === 'package' ? `/paquetes/${offer.id}` : `/tours/${offer.id}`;
  const detailHref =
    preferredStartDate && /^\d{4}-\d{2}-\d{2}$/.test(preferredStartDate)
      ? `${baseHref}?startDate=${encodeURIComponent(preferredStartDate)}`
      : baseHref;
  const destination = offer.destinationHint || inferDestination(`${offer.name} ${offer.description}`);
  const primaryImg = offer.images.find((i) => i.isPrimary)?.url ?? offer.images[0]?.url;
  const originalNumeric = offer.originalPriceHint ? parseDecimal(offer.originalPriceHint) : 0;
  const currentNumeric = parseDecimal(offer.price);
  const hasDiscount = Boolean(offer.originalPriceHint && originalNumeric > currentNumeric);
  const discountPct =
    hasDiscount && originalNumeric > 0
      ? Math.round(((originalNumeric - currentNumeric) / originalNumeric) * 100)
      : 0;
  const saved = isSaved(offer.id);
  const savedPayload: SavedTravelItem = {
    id: offer.id,
    kind: offer.type === 'package' ? 'package' : 'tour',
    title: offer.name,
    subtitle: `${destination} · ${offer.durationDays === 1 ? 'Full Day' : `${offer.durationDays} días`}`,
    priceLabel: formatPen(offer.price),
    href: baseHref,
    imageUrl: primaryImg,
  };

  return (
    <article className="hairline-card hairline-card-hover rounded-2xl overflow-hidden flex flex-col h-full group">
      <div className="relative h-60 overflow-hidden bg-[#F3EDE2]">
        <Link to={detailHref} className="block w-full h-full">
          <PeruPhoto
            src={primaryImg}
            alt={offer.name}
            category={offer.type === 'package' ? 'package' : 'tour'}
            seedIndex={seedIndex}
            hintText={`${offer.destinationHint ?? ''} ${offer.name} ${offer.description}`}
            className="w-full h-full object-cover transition-transform duration-700 group-hover:scale-105"
          />
          <div className="absolute inset-0 bg-gradient-to-t from-[#0B1720]/60 via-transparent to-transparent" />

          <div className="absolute top-3.5 left-3.5 right-14 flex flex-wrap gap-1.5">
            <span className="px-2.5 py-1 rounded-full bg-[#FFFCF8]/95 text-[#12232E] text-[10px] font-bold uppercase tracking-wider shadow-sm">
              {offer.type === 'package' ? 'Paquete Turístico' : 'Tour Turístico'}
            </span>
            {effectiveTrendingRank !== null && (
              <span className="px-2.5 py-1 rounded-full bg-[#12232E]/92 text-[#F0BC5E] border border-[#C89B54]/45 text-[10px] font-bold uppercase tracking-wider shadow-sm inline-flex items-center gap-1">
                <Flame className="w-3 h-3 text-[#FF8A5B] fill-current" />
                {effectiveTrendingRank <= 3 ? `Top #${effectiveTrendingRank} Tendencia` : 'En Tendencia'}
              </span>
            )}
            {offer.badgeHint && (
              <span className="px-2.5 py-1 rounded-full bg-[#B84A27] text-white text-[10px] font-bold uppercase tracking-wider shadow-sm inline-flex items-center gap-1">
                <Sparkles className="w-2.5 h-2.5" />
                {offer.badgeHint}
              </span>
            )}
            {discountPct >= 5 && (
              <span className="px-2.5 py-1 rounded-full bg-[#15523F] text-white text-[10px] font-bold uppercase tracking-wider shadow-sm">
                -{discountPct}% hoy
              </span>
            )}
          </div>

          <span className="absolute bottom-3 left-3.5 inline-flex items-center gap-1 text-[11px] font-medium text-[#FAF7F2] drop-shadow">
            <MapPin className="w-3.5 h-3.5 text-[#C89B54]" />
            {destination.toLowerCase().includes('perú')
              ? `${destination} · Ruta verificada`
              : `${destination}, Perú`}
          </span>
        </Link>

        <button
          type="button"
          onClick={() => toggleSaved(savedPayload)}
          aria-label={saved ? `Quitar ${offer.name} de guardados` : `Guardar ${offer.name}`}
          aria-pressed={saved}
          className={`absolute top-3 right-3 z-10 w-10 h-10 sm:w-9 sm:h-9 rounded-full border flex items-center justify-center shadow-sm transition-all cursor-pointer ${
            saved
              ? 'bg-[#B84A27] border-[#B84A27] text-white'
              : 'bg-[#FFFCF8]/95 border-[#E5DDD0] text-[#12232E] hover:border-[#B84A27] hover:text-[#B84A27]'
          }`}
        >
          <Heart className={`w-4 h-4 ${saved ? 'fill-current' : ''}`} />
        </button>
      </div>

      <div className="p-6 flex flex-col flex-1">
        <div className="flex items-center justify-between gap-2 text-[11px] text-[#5C6B73] mb-2.5">
          <span className="inline-flex items-center gap-1.5 font-medium">
            <Clock className="w-3.5 h-3.5 text-[#B84A27]" />
            {offer.durationDays === 1 ? 'Full Day · 1 día' : `${offer.durationDays} días`}
          </span>
          {offer.nextDepartureHint && (
            <span className="text-[#1B5E4A] font-semibold">{offer.nextDepartureHint}</span>
          )}
        </div>

        <Link
          to={detailHref}
          className="font-editorial text-[22px] leading-[1.18] font-medium text-[#12232E] group-hover:text-[#B84A27] transition-colors line-clamp-2"
        >
          {offer.name}
        </Link>

        <p className="text-xs text-[#5C6B73] leading-relaxed mt-2.5 line-clamp-2 flex-1">
          {offer.description}
        </p>

        <div className="mt-5 pt-4 border-t border-[#E5DDD0] flex items-end justify-between gap-3">
          <div>
            <span className="block text-[10px] uppercase tracking-wider text-[#5C6B73]">
              Tarifa oficial por viajero
            </span>
            <div className="flex items-baseline gap-2 mt-0.5">
              <strong className="font-editorial text-2xl font-semibold text-[#12232E] tabular-nums">
                {formatPen(offer.price)}
              </strong>
              {hasDiscount && (
                <span className="text-xs text-[#5C6B73] line-through tabular-nums">
                  {formatPen(offer.originalPriceHint)}
                </span>
              )}
            </div>
          </div>

          <Link
            to={detailHref}
            aria-label={`Explorar ${offer.name}`}
            className="w-10 h-10 rounded-full border border-[#E5DDD0] bg-[#FAF7F2] text-[#B84A27] group-hover:bg-[#B84A27] group-hover:border-[#B84A27] group-hover:text-white flex items-center justify-center transition-colors shrink-0"
          >
            <ArrowUpRight className="w-4 h-4" />
          </Link>
        </div>
      </div>
    </article>
  );
};

export const HotelEditorialCard: React.FC<{
  hotel: HotelPublicItemDto;
  seedIndex?: number;
  trendingRank?: number | null;
}> = ({ hotel, seedIndex = 0, trendingRank }) => {
  const { isSaved, toggleSaved } = useFavorites();
  const liveTrending = useTrendingEntry('hotels', hotel.id);
  const effectiveTrendingRank = trendingRank ?? liveTrending?.rank ?? null;
  const meta = extractHotelEditorialMeta(hotel);
  const primaryImg = hotel.images.find((i) => i.isPrimary)?.url ?? hotel.images[0]?.url;
  const visibleServices = hotel.services.slice(0, 4);
  const remainingServices = Math.max(0, hotel.services.length - visibleServices.length);
  const saved = isSaved(hotel.id);

  return (
    <article className="hairline-card hairline-card-hover rounded-2xl overflow-hidden flex flex-col h-full group">
      <div className="relative h-56 overflow-hidden bg-[#F3EDE2]">
        <Link to={`/hoteles/${hotel.id}`} className="block w-full h-full">
          <PeruPhoto
            src={primaryImg}
            alt={hotel.name}
            category="hotel"
            seedIndex={seedIndex}
            hintText={`${meta.destination} ${hotel.name}`}
            className="w-full h-full object-cover transition-transform duration-700 group-hover:scale-105"
          />
          <div className="absolute inset-0 bg-gradient-to-t from-[#0B1720]/75 via-[#0B1720]/15 to-transparent" />

          <div className="absolute top-3.5 left-3.5 right-14 flex flex-wrap items-center gap-1.5">
            {hotel.hasAvailability ? (
              <span className="px-2.5 py-1 rounded-full bg-[#E7F3EE]/95 text-[#15523F] text-[10px] font-bold uppercase tracking-wider shadow-xs">
                Disponible
              </span>
            ) : (
              <span className="px-2.5 py-1 rounded-full bg-[#FBECE9]/95 text-[#8E2B17] text-[10px] font-bold uppercase tracking-wider shadow-xs">
                Sin disponibilidad
              </span>
            )}
            {effectiveTrendingRank !== null && (
              <span className="px-2.5 py-1 rounded-full bg-[#12232E]/92 text-[#F0BC5E] border border-[#C89B54]/45 text-[10px] font-bold uppercase tracking-wider shadow-xs inline-flex items-center gap-1">
                <Flame className="w-3 h-3 text-[#FF8A5B] fill-current" />
                {effectiveTrendingRank <= 3 ? `Top #${effectiveTrendingRank} Tendencia` : 'En Tendencia'}
              </span>
            )}

            <span className="px-2.5 py-1 rounded-full bg-[#12232E]/88 backdrop-blur-xs text-[#F2CB88] text-[10px] font-semibold tracking-wide inline-flex items-center gap-1">
              {meta.stars ? (
                <>
                  <span
                    role="img"
                    className="inline-flex items-center gap-0.5"
                    aria-label={`${meta.stars} estrellas`}
                  >
                    {Array.from({ length: meta.stars }).map((_, sIdx) => (
                      <Star key={sIdx} className="w-2.5 h-2.5 fill-current" aria-hidden="true" />
                    ))}
                  </span>
                  <span aria-hidden="true">·</span>
                </>
              ) : null}
              <span>{meta.categoryBadge}</span>
            </span>
          </div>

          <div className="absolute bottom-3 left-3.5 right-3.5 flex items-center justify-between gap-2 text-[11px] font-medium text-[#FAF7F2]">
            <span className="inline-flex items-center gap-1 truncate">
              <MapPin className="w-3.5 h-3.5 text-[#C89B54] shrink-0" />
              <span className="truncate">{meta.proximity}</span>
            </span>
            <span className="text-[10px] text-[#FAF7F2]/80 shrink-0">{meta.destination}</span>
          </div>
        </Link>

        <button
          type="button"
          onClick={() =>
            toggleSaved({
              id: hotel.id,
              kind: 'hotel',
              title: hotel.name,
              subtitle: `${meta.destination} · ${meta.proximity}`,
              priceLabel: hotel.lowestBasePrice ? `Desde ${formatPen(hotel.lowestBasePrice)}` : 'Consultar',
              href: `/hoteles/${hotel.id}`,
              imageUrl: primaryImg,
            })
          }
          aria-label={saved ? `Quitar ${hotel.name} de guardados` : `Guardar ${hotel.name}`}
          aria-pressed={saved}
          className={`absolute top-3 right-3 z-10 w-10 h-10 sm:w-9 sm:h-9 rounded-full border flex items-center justify-center shadow-sm transition-all cursor-pointer ${
            saved
              ? 'bg-[#B84A27] border-[#B84A27] text-white'
              : 'bg-[#FFFCF8]/95 border-[#E5DDD0] text-[#12232E] hover:border-[#B84A27] hover:text-[#B84A27]'
          }`}
        >
          <Heart className={`w-4 h-4 ${saved ? 'fill-current' : ''}`} />
        </button>
      </div>

      <div className="p-6 flex flex-col flex-1">
        <Link
          to={`/hoteles/${hotel.id}`}
          className="font-editorial text-[22px] leading-tight font-medium text-[#12232E] group-hover:text-[#B84A27] transition-colors"
        >
          {hotel.name}
        </Link>

        <p className="text-[11px] text-[#5C6B73] mt-1.5 font-medium line-clamp-1">
          {meta.location}
        </p>

        <p className="text-xs text-[#5C6B73] leading-relaxed mt-2 line-clamp-2 flex-1">
          {meta.summaryText}
        </p>

        <div className="mt-3 pt-2.5 border-t border-[#E5DDD0]/70 flex items-center justify-between gap-2 text-[11px] text-[#5C6B73]">
          <span className="inline-flex items-center gap-1.5 font-medium text-[#12232E]">
            <Clock className="w-3.5 h-3.5 text-[#1B5E4A]" />
            Check-in {meta.checkIn} · Out {meta.checkOut}
          </span>
        </div>

        <div className="flex flex-wrap gap-1.5 mt-3">
          {visibleServices.map((srv) => (
            <span
              key={srv}
              className="px-2.5 py-1 rounded-md bg-[#F3EDE2] text-[#263D4D] text-[10px] font-medium line-clamp-1"
            >
              {srv}
            </span>
          ))}
          {remainingServices > 0 && (
            <span className="px-2 py-1 rounded-md bg-[#FAF7F2] border border-[#E5DDD0] text-[#5C6B73] text-[10px] font-semibold">
              +{remainingServices} más
            </span>
          )}
        </div>

        <div className="mt-5 pt-4 border-t border-[#E5DDD0] flex items-end justify-between gap-3">
          <div>
            <span className="block text-[10px] uppercase tracking-wider text-[#5C6B73]">
              Tarifa base más baja (24h)
            </span>
            <div className="flex items-baseline gap-1.5 mt-0.5">
              <span className="text-[11px] text-[#5C6B73] font-medium">Desde</span>
              <strong className="font-editorial text-2xl font-semibold text-[#12232E] tabular-nums">
                {hotel.lowestBasePrice ? formatPen(hotel.lowestBasePrice) : 'Consultar'}
              </strong>
            </div>
          </div>

          <Link
            to={`/hoteles/${hotel.id}`}
            aria-label={`Ver detalles de ${hotel.name}`}
            className="w-10 h-10 rounded-full border border-[#E5DDD0] bg-[#FAF7F2] text-[#1B5E4A] group-hover:bg-[#1B5E4A] group-hover:border-[#1B5E4A] group-hover:text-white flex items-center justify-center transition-colors shrink-0"
          >
            <ArrowUpRight className="w-4 h-4" />
          </Link>
        </div>
      </div>
    </article>
  );
};

export const PhotoLightboxModal: React.FC<{
  open: boolean;
  title: string;
  images: Array<{ id?: string; url?: string | null }>;
  activeIndex: number;
  category?: 'tour' | 'package' | 'hotel' | 'room';
  hintText?: string;
  onSelectIndex: (index: number) => void;
  onClose: () => void;
}> = ({
  open,
  title,
  images,
  activeIndex,
  category = 'tour',
  hintText = '',
  onSelectIndex,
  onClose,
}) => {
  useEffect(() => {
    if (!open) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
      if (e.key === 'ArrowRight' && images.length > 1) {
        onSelectIndex((activeIndex + 1) % images.length);
      }
      if (e.key === 'ArrowLeft' && images.length > 1) {
        onSelectIndex((activeIndex - 1 + images.length) % images.length);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [open, images.length, activeIndex, onSelectIndex, onClose]);

  if (!open || images.length === 0) return null;

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label={`Galería fotográfica de ${title}`}
      className="fixed inset-0 z-50 bg-[#0B1720]/94 backdrop-blur-md flex flex-col justify-between p-4 sm:p-6 animate-fade-in"
      onClick={onClose}
    >
      <div
        className="max-w-6xl w-full mx-auto flex items-center justify-between gap-4 text-[#FAF7F2]"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="min-w-0">
          <p className="text-[10px] font-bold uppercase tracking-[0.2em] text-[#C89B54]">
            Galería Oficial · Vista {activeIndex + 1} de {images.length}
          </p>
          <h2 className="font-editorial text-lg sm:text-2xl truncate">{title}</h2>
        </div>

        <button
          type="button"
          onClick={onClose}
          aria-label="Cerrar galería"
          className="w-10 h-10 rounded-full bg-white/10 hover:bg-white/20 text-white flex items-center justify-center transition-colors cursor-pointer shrink-0"
        >
          <X className="w-5 h-5" />
        </button>
      </div>

      <div
        className="relative max-w-5xl w-full mx-auto my-4 flex-1 min-h-0 flex items-center justify-center"
        onClick={(e) => e.stopPropagation()}
      >
        {images.length > 1 && (
          <button
            type="button"
            onClick={() => onSelectIndex((activeIndex - 1 + images.length) % images.length)}
            aria-label="Fotografía anterior"
            className="absolute left-2 sm:left-4 z-10 w-11 h-11 rounded-full bg-[#12232E]/85 hover:bg-[#B84A27] text-white border border-white/15 flex items-center justify-center transition-colors cursor-pointer"
          >
            <ChevronLeft className="w-5 h-5" />
          </button>
        )}

        <PeruPhoto
          src={images[activeIndex]?.url}
          alt={`${title} — fotografía ${activeIndex + 1}`}
          category={category}
          seedIndex={activeIndex}
          hintText={hintText || title}
          loading="eager"
          className="max-h-[72vh] max-w-full w-auto h-auto object-contain rounded-2xl shadow-2xl border border-white/10"
        />

        {images.length > 1 && (
          <button
            type="button"
            onClick={() => onSelectIndex((activeIndex + 1) % images.length)}
            aria-label="Fotografía siguiente"
            className="absolute right-2 sm:right-4 z-10 w-11 h-11 rounded-full bg-[#12232E]/85 hover:bg-[#B84A27] text-white border border-white/15 flex items-center justify-center transition-colors cursor-pointer"
          >
            <ChevronRight className="w-5 h-5" />
          </button>
        )}
      </div>

      {images.length > 1 && (
        <div
          className="max-w-3xl w-full mx-auto flex items-center justify-center gap-2 overflow-x-auto py-1"
          onClick={(e) => e.stopPropagation()}
        >
          {images.map((img, idx) => (
            <button
              key={img.id ?? idx}
              type="button"
              onClick={() => onSelectIndex(idx)}
              aria-label={`Ir a fotografía ${idx + 1}`}
              className={`w-16 h-12 rounded-lg overflow-hidden border-2 transition-all shrink-0 cursor-pointer ${
                idx === activeIndex
                  ? 'border-[#C89B54] scale-105'
                  : 'border-white/20 opacity-60 hover:opacity-100'
              }`}
            >
              <PeruPhoto
                src={img.url}
                alt={`${title} miniatura ${idx + 1}`}
                category={category}
                seedIndex={idx}
                hintText={hintText || title}
                className="w-full h-full object-cover"
              />
            </button>
          ))}
        </div>
      )}
    </div>
  );
};

export const LightboxExpandBadge: React.FC<{ onClick: () => void; total: number }> = ({
  onClick,
  total,
}) => (
  <button
    type="button"
    onClick={onClick}
    className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-full bg-[#12232E]/82 hover:bg-[#12232E] backdrop-blur-md text-[11px] font-semibold text-[#FAF7F2] border border-white/15 shadow-sm transition-colors cursor-pointer"
  >
    <Maximize2 className="w-3.5 h-3.5 text-[#C89B54]" />
    Ver galería ({total})
  </button>
);

export interface ReservationTravelVoucherProps {
  reservation: ReservationDto;
  travelerName?: string | null;
  travelerEmail?: string | null;
  providerReference?: string | null;
}

export const ReservationTravelVoucher: React.FC<ReservationTravelVoucherProps> = ({
  reservation,
  travelerName,
  travelerEmail,
  providerReference,
}) => {
  const [signedVoucher, setSignedVoucher] = useState<ReservationVoucherDto | null>(null);
  const [downloadingPdf, setDownloadingPdf] = useState(false);

  const isEligibleForOfficialVoucher =
    !reservation.id.startsWith('demo-') &&
    (reservation.status === 'confirmed' || reservation.status === 'completed');

  useEffect(() => {
    let active = true;
    if (!isEligibleForOfficialVoucher) {
      setSignedVoucher(null);
      return () => {
        active = false;
      };
    }

    reservationsApi
      .getVoucher(reservation.id)
      .then((dto) => {
        if (active) setSignedVoucher(dto);
      })
      .catch(() => {
        // Degrada silenciosamente al QR local cuando la API no está disponible
      });

    return () => {
      active = false;
    };
  }, [reservation.id, reservation.status, isEligibleForOfficialVoucher]);

  const qrDataPayload = React.useMemo(() => {
    if (signedVoucher?.qrPayload) {
      return signedVoucher.qrPayload;
    }
    const origin =
      typeof window !== 'undefined' && window.location?.origin
        ? window.location.origin
        : 'https://dmgotravel.com';
    if (reservation.id.startsWith('demo-')) {
      return `${origin}/cuenta?orden=${encodeURIComponent(reservation.reservationNumber)}`;
    }
    return `${origin}/checkout/${encodeURIComponent(reservation.id)}`;
  }, [signedVoucher?.qrPayload, reservation.id, reservation.reservationNumber]);

  const qrEncoded = React.useMemo(() => encodeIsoQrCode(qrDataPayload), [qrDataPayload]);

  const handleDownloadPdf = async () => {
    if (isEligibleForOfficialVoucher) {
      setDownloadingPdf(true);
      try {
        const { blob, fileName } = await reservationsApi.downloadVoucherPdf(reservation.id);
        triggerBrowserDownload(
          blob,
          fileName || `Voucher-Oficial-${reservation.reservationNumber}.pdf`
        );
        return;
      } catch {
        // Fallback autónomo al generador PDF 1.4 local si la red se interrumpe
      } finally {
        setDownloadingPdf(false);
      }
    }
    const lines: string[] = [
      '========================================================================',
      '  DM GO TRAVEL - VIAJES PERU PREMIUM | PASE OFICIAL DE VIAJE Y VOUCHER  ',
      '========================================================================',
      '',
      `Orden Oficial      : #${reservation.reservationNumber}`,
      `Estado de Reserva  : ${reservation.status.toUpperCase()}`,
      `Titular Registrado : ${travelerName || 'Viajero Titular DM GO TRAVEL'}`,
      `Correo Verificado  : ${travelerEmail || 'Registrado en cuenta'}`,
      `Importe Validado   : ${formatPen(reservation.total)} PEN (Soles Peruanos)`,
      ...(providerReference ? [`Referencia Culqi   : ${providerReference}`] : []),
      '',
      '------------------------------------------------------------------------',
      '  1. DETALLE DE EXPERIENCIA TURISTICA',
      '------------------------------------------------------------------------',
      `Experiencia        : ${reservation.offerNameHint || 'Experiencia turistica oficial DM GO TRAVEL'}`,
      `Salida Programada  : ${
        reservation.departure
          ? formatLimaDateTime(reservation.departure.startDate)
          : 'Confirmada segun itinerario'
      } (Hora de Peru)`,
      `Pasajeros          : ${reservation.travelers} ${
        reservation.travelers === 1 ? 'viajero' : 'viajeros'
      }`,
      '',
      '------------------------------------------------------------------------',
      '  2. ALOJAMIENTO ALIADO',
      '------------------------------------------------------------------------',
      ...(reservation.lodging
        ? [
            `Propiedad Aliada   : ${reservation.lodging.hotelName}`,
            `Tipo Habitacion    : ${reservation.lodging.roomTypeName}`,
            `Estadia (24h)      : ${reservation.lodging.nights} ${
              reservation.lodging.nights === 1 ? 'noche' : 'noches'
            } (${formatLimaDate(reservation.lodging.checkInDate)} -> ${formatLimaDate(
              reservation.lodging.checkOutDate
            )})`,
            `Subtotal Hotel     : ${formatPen(reservation.lodging.subtotal)} PEN`,
          ]
        : ['Modalidad          : Solo experiencia turistica (sin hotel adicional)']),
      '',
      '------------------------------------------------------------------------',
      '  3. ASISTENCIA EN RUTA Y PRESENTACION',
      '------------------------------------------------------------------------',
      'Presenta este comprobante digital o impreso 15 minutos antes de la salida.',
      `WhatsApp Concierge : ${DMGO_AGENCY_CONTACT.phones[0]} / ${DMGO_AGENCY_CONTACT.phones[1]}`,
      `Canal Oficial      : ${DMGO_AGENCY_CONTACT.socialHandle}`,
      `Emitido el         : ${formatLimaDateTime(new Date().toISOString())} (Hora de Peru)`,
      '========================================================================',
    ];

    const pdfBytes = buildValidPdf14Bytes(lines);
    const pdfCopy = new Uint8Array(pdfBytes.byteLength);
    pdfCopy.set(pdfBytes);
    const blob = new Blob([pdfCopy], { type: 'application/pdf' });
    triggerBrowserDownload(blob, `Pase-Viaje-${reservation.reservationNumber}.pdf`);
  };

  return (
    <section
      aria-label={`Pase oficial de viaje ${reservation.reservationNumber}`}
      className="printable-voucher animate-stage-swap rounded-2xl overflow-hidden border border-[#D2C4AE] bg-[#FFFCF8] shadow-[0_18px_38px_-20px_rgba(18,35,46,0.2)]"
    >
      {/* Cabecera tipo Pase de Abordaje Editorial */}
      <div className="bg-[#12232E] text-[#FFFCF8] px-5 sm:px-7 py-4 flex flex-wrap items-center justify-between gap-4">
        <div className="flex items-center gap-3">
          <div className="w-10 h-10 rounded-xl bg-white/10 border border-[#C89B54]/45 flex items-center justify-center text-[#F0BC5E] shrink-0">
            <QrCode className="w-5 h-5" />
          </div>
          <div>
            <span className="block text-[10px] font-bold uppercase tracking-[0.18em] text-[#F0BC5E]">
              Pase Oficial de Viaje · DM GO TRAVEL
            </span>
            <h3 className="font-editorial text-xl sm:text-2xl font-medium text-[#FFFCF8]">
              Orden #{reservation.reservationNumber}
            </h3>
          </div>
        </div>

        <div className="no-print flex flex-wrap items-center gap-2">
          <button
            type="button"
            disabled={downloadingPdf}
            onClick={handleDownloadPdf}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-[#B84A27] hover:bg-[#943618] disabled:opacity-60 text-white text-xs font-bold transition-colors cursor-pointer"
          >
            <Download className="w-3.5 h-3.5" />
            {downloadingPdf ? 'Emitiendo PDF...' : 'Descargar PDF Oficial'}
          </button>
          <button
            type="button"
            onClick={() => window.print()}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl bg-white/12 hover:bg-white/20 border border-white/20 text-[#FFFCF8] text-xs font-bold transition-colors cursor-pointer"
          >
            <Printer className="w-3.5 h-3.5" />
            Imprimir pase
          </button>
        </div>
      </div>

      {/* Cuerpo dividido con línea troquelada y código QR vectorial */}
      <div className="grid grid-cols-1 lg:grid-cols-12">
        <div className="lg:col-span-9 p-5 sm:p-7 space-y-5">
          <div className="flex flex-wrap items-start justify-between gap-3 pb-4 border-b border-dashed border-[#D8CCBA]">
            <div className="space-y-1">
              <span className="text-[10px] font-bold uppercase tracking-wider text-[#5C6B73]">
                Experiencia reservada
              </span>
              <p className="font-editorial text-2xl font-medium text-[#12232E]">
                {reservation.offerNameHint || 'Experiencia turística oficial DM GO TRAVEL'}
              </p>
            </div>
            <StatusPill status={reservation.status} />
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4 text-xs">
            <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-3.5 space-y-1">
              <span className="text-[10px] font-bold uppercase tracking-wider text-[#5C6B73] block">
                Salida y pasajeros
              </span>
              <strong className="text-[#12232E] block">
                {reservation.departure
                  ? formatLimaDateTime(reservation.departure.startDate)
                  : 'Horario confirmado'}
              </strong>
              <span className="text-[#5C6B73] block">
                {reservation.travelers}{' '}
                {reservation.travelers === 1 ? 'viajero titular' : 'viajeros confirmados'}
              </span>
            </div>

            <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-3.5 space-y-1">
              <span className="text-[10px] font-bold uppercase tracking-wider text-[#5C6B73] block">
                Alojamiento aliado
              </span>
              {reservation.lodging ? (
                <>
                  <strong className="text-[#15523F] block">{reservation.lodging.hotelName}</strong>
                  <span className="text-[#5C6B73] block">
                    {reservation.lodging.roomTypeName} · {reservation.lodging.nights}n (
                    {formatLimaDate(reservation.lodging.checkInDate)} →{' '}
                    {formatLimaDate(reservation.lodging.checkOutDate)})
                  </span>
                </>
              ) : (
                <span className="text-[#5C6B73] block">
                  Modalidad solo experiencia turística
                </span>
              )}
            </div>

            <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-3.5 space-y-1">
              <span className="text-[10px] font-bold uppercase tracking-wider text-[#5C6B73] block">
                Titular y pago validado
              </span>
              <strong className="text-[#12232E] block truncate">
                {travelerName || travelerEmail || 'Viajero Verificado'}
              </strong>
              <span className="font-mono text-[#15523F] font-bold block">
                {formatPen(reservation.total)} PEN
              </span>
            </div>
          </div>

          <div className="pt-2 flex flex-wrap items-center justify-between gap-2 text-[11px] text-[#5C6B73]">
            <span>
              Asistencia en ruta WhatsApp:{' '}
              <strong className="text-[#12232E]">
                {DMGO_AGENCY_CONTACT.phones[0]} · {DMGO_AGENCY_CONTACT.phones[1]}
              </strong>
            </span>
            {providerReference && (
              <span className="font-mono text-[#12232E]">Ref. pago: {providerReference}</span>
            )}
          </div>
        </div>

        {/* Talón derecho con QR real ISO/IEC 18004 escaneable */}
        <div className="lg:col-span-3 border-t lg:border-t-0 lg:border-l border-dashed border-[#D2C4AE] bg-[#FAF7F2] p-5 flex flex-col items-center justify-center text-center gap-2.5">
          <div className="p-2 rounded-xl bg-white border border-[#DFD4C3] shadow-2xs">
            <svg
              viewBox={`-4 -4 ${qrEncoded.size + 8} ${qrEncoded.size + 8}`}
              shapeRendering="crispEdges"
              className="w-28 h-28 text-[#12232E]"
              role="img"
              aria-label={`Código QR escaneable de la orden ${reservation.reservationNumber}`}
            >
              <rect
                x={-4}
                y={-4}
                width={qrEncoded.size + 8}
                height={qrEncoded.size + 8}
                fill="#FFFFFF"
              />
              {qrEncoded.modules.map((row, rIdx) =>
                row.map((cell, cIdx) =>
                  cell ? (
                    <rect
                      key={`${rIdx}-${cIdx}`}
                      x={cIdx}
                      y={rIdx}
                      width="1"
                      height="1"
                      fill="currentColor"
                    />
                  ) : null
                )
              )}
            </svg>
          </div>
          <div className="space-y-0.5">
            <span className="font-mono text-xs font-bold text-[#12232E] block">
              #{reservation.reservationNumber}
            </span>
            {signedVoucher ? (
              <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full bg-[#E7F3EE] text-[#15523F] border border-[#B6DEC9] text-[9px] font-bold uppercase tracking-wider">
                <ShieldCheck className="w-2.5 h-2.5" />
                {signedVoucher.signatureThumbprint}
              </span>
            ) : (
              <span className="text-[10px] text-[#5C6B73] block">
                Escanea o presenta en embarque
              </span>
            )}
          </div>
        </div>
      </div>
    </section>
  );
};
