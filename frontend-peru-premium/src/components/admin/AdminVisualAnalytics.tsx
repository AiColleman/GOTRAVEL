import React, { useMemo } from 'react';
import {
  Compass,
  Hotel,
  TrendingUp,
  Users,
  Wallet,
  CalendarCheck2,
  Award,
  Sparkles,
} from 'lucide-react';
import { formatPen, parseDecimal } from '../../lib/format';
import type { ReportSummaryDto } from '../../types/api';

function formatAmount(amount: string | number | null | undefined, currency = 'PEN'): string {
  if ((currency || 'PEN').toUpperCase() === 'PEN') return formatPen(amount);
  const num = parseDecimal(amount);
  return `${currency.toUpperCase()} ${num.toLocaleString('es-PE', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })}`;
}

interface DonutSlice {
  label: string;
  value: number;
  color: string;
  softBg: string;
  textColor: string;
}

const SvgDonutChart: React.FC<{
  slices: DonutSlice[];
  centerLabel: string;
  centerValue: string;
  ariaLabel: string;
}> = ({ slices, centerLabel, centerValue, ariaLabel }) => {
  const total = slices.reduce((acc, s) => acc + Math.max(0, s.value), 0);
  const radius = 56;
  const strokeWidth = 16;
  const circumference = 2 * Math.PI * radius;

  const segments = useMemo(() => {
    if (total <= 0) return [];
    let accumulated = 0;
    return slices
      .filter((s) => s.value > 0)
      .map((slice) => {
        const fraction = slice.value / total;
        const dashLength = Math.max(fraction * circumference - 2, 1);
        const dashOffset = -accumulated * circumference;
        accumulated += fraction;
        return {
          ...slice,
          fraction,
          dashLength,
          dashOffset,
        };
      });
  }, [slices, total, circumference]);

  return (
    <div className="relative w-40 h-40 shrink-0 mx-auto">
      <svg
        viewBox="0 0 148 148"
        className="w-full h-full -rotate-90"
        role="img"
        aria-label={ariaLabel}
      >
        <circle
          cx="74"
          cy="74"
          r={radius}
          fill="none"
          stroke="#EFE8DC"
          strokeWidth={strokeWidth}
        />
        {segments.map((seg) => (
          <circle
            key={seg.label}
            cx="74"
            cy="74"
            r={radius}
            fill="none"
            stroke={seg.color}
            strokeWidth={strokeWidth}
            strokeDasharray={`${seg.dashLength} ${circumference}`}
            strokeDashoffset={seg.dashOffset}
            strokeLinecap="round"
            className="transition-all duration-500 ease-out"
          />
        ))}
      </svg>
      <div className="absolute inset-0 flex flex-col items-center justify-center text-center px-3">
        <span className="text-[10px] font-semibold uppercase tracking-[0.12em] text-[#5C6B73]">
          {centerLabel}
        </span>
        <strong className="font-editorial text-lg leading-tight text-[#12232E] tabular-nums mt-0.5">
          {centerValue}
        </strong>
      </div>
    </div>
  );
};

export const TourismAnalyticsPanel: React.FC<{
  summary: ReportSummaryDto;
}> = ({ summary }) => {
  const touristVal = parseDecimal(summary.contractedTouristTotal);
  const lodgingVal = parseDecimal(summary.contractedLodgingTotal);
  const totalContracted = parseDecimal(summary.contractedTotal) || touristVal + lodgingVal;

  const touristPct = totalContracted > 0 ? Math.round((touristVal / totalContracted) * 100) : 0;
  const lodgingPct = totalContracted > 0 ? 100 - touristPct : 0;

  const totalRes = summary.totalReservations;
  const confirmedAndCompleted = summary.confirmedCount + summary.completedCount;
  const conversionRate = totalRes > 0 ? Math.round((confirmedAndCompleted / totalRes) * 100) : 0;
  const avgTicketPerReservation = totalRes > 0 ? totalContracted / totalRes : 0;
  const avgTicketPerTraveler =
    summary.totalTravelers > 0 ? totalContracted / summary.totalTravelers : 0;

  const revenueSlices: DonutSlice[] = [
    {
      label: 'Tours y Paquetes',
      value: touristVal,
      color: '#B84A27',
      softBg: 'bg-[#F7EAE4]',
      textColor: 'text-[#943618]',
    },
    {
      label: 'Hoteles Aliados',
      value: lodgingVal,
      color: '#1B5E4A',
      softBg: 'bg-[#E7F3EE]',
      textColor: 'text-[#15523F]',
    },
  ];

  const statusSlices: DonutSlice[] = [
    {
      label: 'Confirmadas',
      value: summary.confirmedCount,
      color: '#1B5E4A',
      softBg: 'bg-[#E7F3EE]',
      textColor: 'text-[#15523F]',
    },
    {
      label: 'Completadas',
      value: summary.completedCount,
      color: '#1D4663',
      softBg: 'bg-[#E6EFF5]',
      textColor: 'text-[#1D4663]',
    },
    {
      label: 'Pendientes',
      value: summary.pendingCount,
      color: '#C89B54',
      softBg: 'bg-[#FBF4E4]',
      textColor: 'text-[#855814]',
    },
    {
      label: 'Canceladas',
      value: summary.cancelledCount,
      color: '#B84A27',
      softBg: 'bg-[#FBECE9]',
      textColor: 'text-[#8E2B17]',
    },
  ];

  return (
    <section
      aria-label="Analítica visual turística"
      className="grid grid-cols-1 xl:grid-cols-12 gap-5"
    >
      {/* Tarjeta 1: Composición Comercial (Tours vs Hoteles) */}
      <div className="xl:col-span-5 hairline-card rounded-2xl p-6 bg-white flex flex-col justify-between gap-5 shadow-[0_1px_2px_rgba(18,35,46,0.04)]">
        <div className="flex items-start justify-between gap-3">
          <div>
            <span className="inline-flex items-center gap-1.5 text-[10px] font-bold uppercase tracking-[0.14em] text-[#B84A27]">
              <Sparkles className="w-3.5 h-3.5" />
              Mix de Servicios
            </span>
            <h3 className="font-editorial text-xl text-[#12232E] mt-0.5">
              Composición de Ventas
            </h3>
          </div>
          <span className="text-[11px] font-semibold px-2.5 py-1 rounded-full bg-[#FAF7F2] border border-[#E5DDD0] text-[#5C6B73]">
            {summary.contractedCurrency || 'PEN'}
          </span>
        </div>

        <div className="flex flex-col sm:flex-row items-center gap-6">
          <SvgDonutChart
            slices={revenueSlices}
            centerLabel="Total"
            centerValue={formatPen(totalContracted)}
            ariaLabel={`Gráfico circular de ventas: ${touristPct}% tours y paquetes, ${lodgingPct}% hoteles aliados`}
          />

          <div className="flex-1 w-full space-y-3">
            <div className="p-3 rounded-xl bg-[#FAF7F2] border border-[#EFE8DC]">
              <div className="flex items-center justify-between text-xs">
                <span className="inline-flex items-center gap-2 font-semibold text-[#12232E]">
                  <span className="w-2.5 h-2.5 rounded-full bg-[#B84A27]" />
                  Tours y Paquetes
                </span>
                <span className="font-bold text-[#943618] tabular-nums">{touristPct}%</span>
              </div>
              <div className="mt-1.5 flex items-baseline justify-between">
                <strong className="text-sm font-bold text-[#12232E] tabular-nums">
                  {formatPen(touristVal)}
                </strong>
                <span className="text-[11px] text-[#5C6B73]">
                  {summary.byOffer.length} {summary.byOffer.length === 1 ? 'oferta' : 'ofertas'}
                </span>
              </div>
            </div>

            <div className="p-3 rounded-xl bg-[#FAF7F2] border border-[#EFE8DC]">
              <div className="flex items-center justify-between text-xs">
                <span className="inline-flex items-center gap-2 font-semibold text-[#12232E]">
                  <span className="w-2.5 h-2.5 rounded-full bg-[#1B5E4A]" />
                  Hoteles Aliados
                </span>
                <span className="font-bold text-[#15523F] tabular-nums">{lodgingPct}%</span>
              </div>
              <div className="mt-1.5 flex items-baseline justify-between">
                <strong className="text-sm font-bold text-[#12232E] tabular-nums">
                  {formatPen(lodgingVal)}
                </strong>
                <span className="text-[11px] text-[#5C6B73]">
                  {summary.byHotel.length} {summary.byHotel.length === 1 ? 'hotel' : 'hoteles'}
                </span>
              </div>
            </div>
          </div>
        </div>
      </div>

      {/* Tarjeta 2: Embudo y Estados de Reserva */}
      <div className="xl:col-span-4 hairline-card rounded-2xl p-6 bg-white flex flex-col justify-between gap-4 shadow-[0_1px_2px_rgba(18,35,46,0.04)]">
        <div className="flex items-start justify-between gap-2">
          <div>
            <span className="inline-flex items-center gap-1.5 text-[10px] font-bold uppercase tracking-[0.14em] text-[#1B5E4A]">
              <CalendarCheck2 className="w-3.5 h-3.5" />
              Salud Operativa
            </span>
            <h3 className="font-editorial text-xl text-[#12232E] mt-0.5">
              Efectividad de Reservas
            </h3>
          </div>
          <span className="inline-flex items-center gap-1 px-2.5 py-1 rounded-full bg-[#E7F3EE] text-[#15523F] text-xs font-bold tabular-nums">
            {conversionRate}% efectivas
          </span>
        </div>

        {/* Barra segmentada proporcional */}
        <div className="space-y-2">
          <div
            className="h-3.5 w-full rounded-full bg-[#EFE8DC] overflow-hidden flex gap-0.5 p-0.5"
            aria-label="Distribución porcentual por estado de reserva"
          >
            {statusSlices.map((s) => {
              const pct = totalRes > 0 ? (s.value / totalRes) * 100 : 0;
              if (pct <= 0) return null;
              return (
                <div
                  key={s.label}
                  style={{ width: `${pct}%`, backgroundColor: s.color }}
                  className="h-full rounded-full transition-all duration-500"
                  title={`${s.label}: ${s.value} (${Math.round(pct)}%)`}
                />
              );
            })}
          </div>
          <p className="text-[11px] text-[#5C6B73]">
            {confirmedAndCompleted} de {totalRes}{' '}
            {totalRes === 1 ? 'reserva confirmada o completada' : 'reservas confirmadas o completadas'}
          </p>
        </div>

        <div className="grid grid-cols-2 gap-2.5">
          {statusSlices.map((s) => {
            const pct = totalRes > 0 ? Math.round((s.value / totalRes) * 100) : 0;
            return (
              <div
                key={s.label}
                className="rounded-xl px-3 py-2.5 bg-[#FAF7F2] border border-[#EFE8DC] flex items-center justify-between gap-2"
              >
                <div className="min-w-0">
                  <div className="flex items-center gap-1.5">
                    <span
                      className="w-2 h-2 rounded-full shrink-0"
                      style={{ backgroundColor: s.color }}
                    />
                    <span className="text-[11px] font-medium text-[#5C6B73] truncate">
                      {s.label}
                    </span>
                  </div>
                  <strong className={`block text-base font-bold tabular-nums mt-0.5 ${s.textColor}`}>
                    {s.value}
                  </strong>
                </div>
                <span className="text-[10px] font-bold text-[#5C6B73] tabular-nums">{pct}%</span>
              </div>
            );
          })}
        </div>
      </div>

      {/* Tarjeta 3: Métricas de Rendimiento Turístico (Ticket Promedio y Ocupación) */}
      <div className="xl:col-span-3 rounded-2xl p-6 bg-gradient-to-br from-[#12232E] via-[#172E3D] to-[#0E1C26] text-[#FAF7F2] border border-[#243B4A] flex flex-col justify-between gap-4 shadow-sm">
        <div>
          <span className="inline-flex items-center gap-1.5 text-[10px] font-bold uppercase tracking-[0.16em] text-[#C89B54]">
            <TrendingUp className="w-3.5 h-3.5" />
            Indicadores Turísticos
          </span>
          <h3 className="font-editorial text-xl text-white mt-0.5">
            Rendimiento Comercial
          </h3>
        </div>

        <div className="space-y-3">
          <div className="p-3.5 rounded-xl bg-white/6 border border-white/10">
            <div className="flex items-center justify-between text-[11px] text-[#FAF7F2]/75">
              <span>Ticket promedio / reserva</span>
              <Wallet className="w-3.5 h-3.5 text-[#C89B54]" />
            </div>
            <strong className="block font-editorial text-2xl text-white tabular-nums mt-1">
              {formatPen(avgTicketPerReservation)}
            </strong>
          </div>

          <div className="p-3.5 rounded-xl bg-white/6 border border-white/10">
            <div className="flex items-center justify-between text-[11px] text-[#FAF7F2]/75">
              <span>Valor promedio / viajero</span>
              <Users className="w-3.5 h-3.5 text-[#C89B54]" />
            </div>
            <strong className="block font-editorial text-2xl text-white tabular-nums mt-1">
              {formatPen(avgTicketPerTraveler)}
            </strong>
          </div>

          <div className="flex items-center justify-between text-[11px] pt-1 text-[#FAF7F2]/80">
            <span>Grupo promedio</span>
            <strong className="text-[#C89B54] tabular-nums">
              {totalRes > 0 ? (summary.totalTravelers / totalRes).toFixed(1) : '0.0'} pax / orden
            </strong>
          </div>
        </div>
      </div>
    </section>
  );
};

export const RankingBarsList: React.FC<{
  kind: 'offer' | 'hotel';
  summary: ReportSummaryDto;
}> = ({ kind, summary }) => {
  if (kind === 'offer') {
    const items = [...summary.byOffer].sort(
      (a, b) => parseDecimal(b.touristSubtotal) - parseDecimal(a.touristSubtotal)
    );
    const maxVal = items.reduce((m, i) => Math.max(m, parseDecimal(i.touristSubtotal)), 0);
    const sumVal = items.reduce((acc, i) => acc + parseDecimal(i.touristSubtotal), 0);

    if (items.length === 0) {
      return (
        <div className="rounded-xl border border-dashed border-[#D2C6B4] bg-[#FAF7F2]/60 p-6 text-center space-y-1.5">
          <Compass className="w-6 h-6 text-[#C89B54] mx-auto" />
          <p className="text-xs font-semibold text-[#12232E]">Sin reservas para los filtros elegidos.</p>
          <p className="text-[11px] text-[#5C6B73]">
            Prueba ampliando el rango de fechas o limpiando el filtro de experiencia.
          </p>
        </div>
      );
    }

    return (
      <div className="space-y-3">
        {items.map((o, idx) => {
          const val = parseDecimal(o.touristSubtotal);
          const barPct = maxVal > 0 ? Math.max(6, Math.round((val / maxVal) * 100)) : 0;
          const sharePct = sumVal > 0 ? Math.round((val / sumVal) * 100) : 0;
          return (
            <div
              key={o.offerId}
              className="p-3.5 rounded-xl bg-[#FAF7F2] hover:bg-[#F5EFE4] border border-[#E5DDD0] transition-colors space-y-2"
            >
              <div className="flex items-start justify-between gap-3 text-xs">
                <div className="flex items-start gap-2.5 min-w-0">
                  <span
                    className={`w-6 h-6 rounded-lg text-[11px] font-bold flex items-center justify-center shrink-0 mt-0.5 ${
                      idx === 0
                        ? 'bg-[#B84A27] text-white'
                        : 'bg-white border border-[#E5DDD0] text-[#5C6B73]'
                    }`}
                  >
                    {idx === 0 ? <Award className="w-3.5 h-3.5" /> : idx + 1}
                  </span>
                  <div className="min-w-0">
                    <p className="font-bold text-[#12232E] leading-snug">{o.offerName}</p>
                    <div className="flex flex-wrap items-center gap-1.5 mt-1 text-[11px] text-[#5C6B73]">
                      <span className="px-2 py-0.5 rounded-md bg-white border border-[#E5DDD0] font-semibold text-[#12232E]">
                        {o.offerType === 'package' ? 'Paquete' : 'Tour'}
                      </span>
                      <span>· {o.reservations} reservas</span>
                      <span>· {o.travelers} viajeros</span>
                    </div>
                  </div>
                </div>
                <div className="text-right shrink-0">
                  <strong className="block font-bold text-[#12232E] tabular-nums">
                    {formatAmount(o.touristSubtotal, o.currency)}
                  </strong>
                  <span className="text-[10px] font-semibold text-[#B84A27] tabular-nums">
                    {sharePct}% del total
                  </span>
                </div>
              </div>
              <div className="h-1.5 w-full rounded-full bg-[#E8DFD1] overflow-hidden">
                <div
                  className="h-full rounded-full bg-gradient-to-r from-[#B84A27] to-[#C89B54] transition-all duration-500"
                  style={{ width: `${barPct}%` }}
                />
              </div>
            </div>
          );
        })}
      </div>
    );
  }

  const hotels = [...summary.byHotel].sort(
    (a, b) => parseDecimal(b.lodgingSubtotal) - parseDecimal(a.lodgingSubtotal)
  );
  const maxHotel = hotels.reduce((m, i) => Math.max(m, parseDecimal(i.lodgingSubtotal)), 0);
  const sumHotel = hotels.reduce((acc, i) => acc + parseDecimal(i.lodgingSubtotal), 0);

  if (hotels.length === 0) {
    return (
      <div className="rounded-xl border border-dashed border-[#D2C6B4] bg-[#FAF7F2]/60 p-6 text-center space-y-1.5">
        <Hotel className="w-6 h-6 text-[#1B5E4A] mx-auto" />
        <p className="text-xs font-semibold text-[#12232E]">
          Ninguna reserva del período incluyó alojamiento aliado.
        </p>
        <p className="text-[11px] text-[#5C6B73]">
          Cuando un viajero consolide un hotel en Ayacucho aparecerá aquí su desglose.
        </p>
      </div>
    );
  }

  return (
    <div
      tabIndex={0}
      role="region"
      aria-label="Desglose de alojamiento por hotel aliado"
      className="space-y-2.5 max-h-[410px] overflow-y-auto pr-1"
    >
      {hotels.map((h, idx) => {
        const val = parseDecimal(h.lodgingSubtotal);
        const barPct = maxHotel > 0 ? Math.max(6, Math.round((val / maxHotel) * 100)) : 0;
        const sharePct = sumHotel > 0 ? Math.round((val / sumHotel) * 100) : 0;
        return (
          <div
            key={h.hotelId}
            className="p-3.5 rounded-xl bg-[#FAF7F2] hover:bg-[#F5EFE4] border border-[#E5DDD0] transition-colors space-y-2"
          >
            <div className="flex items-start justify-between gap-3 text-xs">
              <div className="flex items-start gap-2.5 min-w-0">
                <span
                  className={`w-6 h-6 rounded-lg text-[11px] font-bold flex items-center justify-center shrink-0 mt-0.5 ${
                    idx === 0
                      ? 'bg-[#1B5E4A] text-white'
                      : 'bg-white border border-[#E5DDD0] text-[#5C6B73]'
                  }`}
                >
                  {idx + 1}
                </span>
                <div className="min-w-0">
                  <p className="font-bold text-[#12232E] leading-snug">{h.hotelName}</p>
                  <p className="text-[11px] text-[#5C6B73] mt-0.5">
                    {h.reservations}{' '}
                    {h.reservations === 1 ? 'reserva con estadía' : 'reservas con estadía'}
                  </p>
                </div>
              </div>
              <div className="text-right shrink-0">
                <strong className="block font-bold text-[#1B5E4A] tabular-nums">
                  {formatAmount(h.lodgingSubtotal, h.currency)}
                </strong>
                <span className="text-[10px] font-semibold text-[#5C6B73] tabular-nums">
                  {sharePct}%
                </span>
              </div>
            </div>
            <div className="h-1.5 w-full rounded-full bg-[#E8DFD1] overflow-hidden">
              <div
                className="h-full rounded-full bg-gradient-to-r from-[#1B5E4A] to-[#4F9A82] transition-all duration-500"
                style={{ width: `${barPct}%` }}
              />
            </div>
          </div>
        );
      })}
    </div>
  );
};
