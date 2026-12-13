import React, { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  AlertTriangle,
  CheckCircle2,
  Database,
  Layers,
  QrCode,
  RefreshCw,
  RotateCcw,
  ShieldCheck,
  Trash2,
  Zap,
} from 'lucide-react';
import { adminApi, vouchersApi } from '../../api/services';
import { useAuth } from '../../context/AuthContext';
import { useToast } from '../../context/ToastContext';
import { formatLimaDateTime } from '../../lib/format';
import type {
  InfrastructureOverviewDto,
  VoucherVerificationResultDto,
} from '../../types/api';

const DEMO_INFRASTRUCTURE_OVERVIEW: InfrastructureOverviewDto = {
  overallStatus: 'Healthy',
  observedAtUtc: new Date().toISOString(),
  dependencies: {
    postgres: {
      name: 'PostgreSQL 16 (SoT)',
      provider: 'Npgsql',
      status: 'Healthy',
      latencyMs: 1.84,
      detail: 'Fuente única de verdad transaccional operativa (Puerto 5433)',
    },
    cache: {
      name: 'Redis 7 (Caché & ZSET)',
      provider: 'Redis',
      status: 'Healthy',
      latencyMs: 0.62,
      detail: 'Conectado · Prefijo dmgo:aws:v1: · Timeout fail-open 200 ms',
    },
    messaging: {
      name: 'RabbitMQ 4 (AMQP 0-9-1)',
      provider: 'RabbitMq',
      status: 'Healthy',
      latencyMs: 1.15,
      detail: 'Exchange dmgo.events · 5 tuberías durables con DLQ',
    },
  },
  cache: {
    provider: 'Redis',
    enabled: true,
    ttlSeconds: 30,
    instancePrefix: 'dmgo:aws:v1:',
    hits: 418,
    misses: 34,
    hitRatioPercent: 92.48,
    writes: 39,
    fallbacks: 0,
    invalidations: 6,
    epochs: {
      catalog: 2,
      hotels: 1,
      mobility: 1,
    },
  },
  queues: [
    {
      key: 'notifications',
      displayName: 'Notificaciones Transaccionales (Outbox -> Resend)',
      routingKey: 'notification.dispatch.requested',
      primaryQueue: 'dmgo.notifications.dispatch',
      readyCount: 0,
      consumerCount: 1,
      retryQueue: 'dmgo.notifications.dispatch.retry',
      retryCount: 0,
      dlqQueue: 'dmgo.notifications.dispatch.dlq',
      dlqCount: 0,
      delayedQueue: null,
      delayedCount: 0,
      brokerConnected: true,
    },
    {
      key: 'audit',
      displayName: 'Recuperación de Auditoría Pendiente',
      routingKey: 'audit.pending.recovery',
      primaryQueue: 'dmgo.audit.recovery',
      readyCount: 0,
      consumerCount: 1,
      retryQueue: 'dmgo.audit.recovery.retry',
      retryCount: 0,
      dlqQueue: 'dmgo.audit.recovery.dlq',
      dlqCount: 0,
      delayedQueue: null,
      delayedCount: 0,
      brokerConnected: true,
    },
    {
      key: 'expiry',
      displayName: 'Expiración y Liberación de Cupos (15m + 5m)',
      routingKey: 'reservation.expiry.check',
      primaryQueue: 'dmgo.reservations.expiry',
      readyCount: 0,
      consumerCount: 1,
      retryQueue: 'dmgo.reservations.expiry.retry',
      retryCount: 0,
      dlqQueue: 'dmgo.reservations.expiry.dlq',
      dlqCount: 0,
      delayedQueue: null,
      delayedCount: 0,
      brokerConnected: true,
    },
    {
      key: 'vouchers',
      displayName: 'Generación Asíncrona de Voucher Oficial QR',
      routingKey: 'voucher.generation.requested',
      primaryQueue: 'dmgo.documents.voucher',
      readyCount: 0,
      consumerCount: 1,
      retryQueue: 'dmgo.documents.voucher.retry',
      retryCount: 0,
      dlqQueue: 'dmgo.documents.voucher.dlq',
      dlqCount: 0,
      delayedQueue: null,
      delayedCount: 0,
      brokerConnected: true,
    },
    {
      key: 'reminders',
      displayName: 'Recordatorio Pre-Expiración (Cola Diferida 10m)',
      routingKey: 'reservation.reminder.due',
      primaryQueue: 'dmgo.reservations.reminder',
      readyCount: 0,
      consumerCount: 1,
      retryQueue: 'dmgo.reservations.reminder.retry',
      retryCount: 0,
      dlqQueue: 'dmgo.reservations.reminder.dlq',
      dlqCount: 0,
      delayedQueue: 'dmgo.reservations.reminder.delay',
      delayedCount: 1,
      brokerConnected: true,
    },
  ],
};

function statusBadgeStyle(status: string): string {
  const s = (status || '').toLowerCase();
  if (s === 'healthy') return 'bg-[#E7F3EE] text-[#15523F] border-[#B6DEC9]';
  if (s === 'degraded') return 'bg-[#FBF4E4] text-[#855814] border-[#E8D2A0]';
  return 'bg-[#FBECE9] text-[#8E2B17] border-[#EABCB3]';
}

function statusLabel(status: string): string {
  const s = (status || '').toLowerCase();
  if (s === 'healthy') return 'Operativo';
  if (s === 'degraded') return 'Degradado (Fail-Open)';
  return 'Sin Conexión';
}

export const AdminInfrastructurePage: React.FC = () => {
  const { apiOnline, isDemoSession } = useAuth();
  const { notifyError, notifySuccess } = useToast();

  const [overview, setOverview] = useState<InfrastructureOverviewDto>(DEMO_INFRASTRUCTURE_OVERVIEW);
  const [loading, setLoading] = useState(true);
  const [autoRefresh, setAutoRefresh] = useState(true);
  const [purgingScope, setPurgingScope] = useState<string | null>(null);
  const [replayingKey, setReplayingKey] = useState<string | null>(null);

  const [voucherCode, setVoucherCode] = useState('');
  const [verifyingQr, setVerifyingQr] = useState(false);
  const [qrResult, setQrResult] = useState<VoucherVerificationResultDto | null>(null);

  const loadOverview = useCallback(async (silent = false) => {
    if (apiOnline !== true || isDemoSession) {
      if (!silent) setLoading(false);
      return;
    }
    if (!silent) setLoading(true);
    try {
      const fresh = await adminApi.getInfrastructureOverview();
      setOverview(fresh);
    } catch (err) {
      if (!silent) {
        notifyError(err instanceof Error ? err.message : 'No se pudo consultar telemetría.');
      }
    } finally {
      if (!silent) setLoading(false);
    }
  }, [apiOnline, isDemoSession, notifyError]);

  useEffect(() => {
    loadOverview(false);
  }, [loadOverview]);

  useEffect(() => {
    if (!autoRefresh) return;
    const timer = window.setInterval(() => {
      loadOverview(true);
    }, 10_000);
    return () => window.clearInterval(timer);
  }, [autoRefresh, loadOverview]);

  const handlePurgeCache = async (scope: 'all' | 'catalog' | 'hotels' | 'mobility') => {
    setPurgingScope(scope);
    try {
      if (!apiOnline || isDemoSession) {
        setOverview((prev) => {
          const nextEpochs = { ...prev.cache.epochs };
          const targets = scope === 'all' ? ['catalog', 'hotels', 'mobility'] : [scope];
          for (const s of targets) {
            nextEpochs[s] = (nextEpochs[s] ?? 0) + 1;
          }
          return {
            ...prev,
            observedAtUtc: new Date().toISOString(),
            cache: {
              ...prev.cache,
              invalidations: prev.cache.invalidations + targets.length,
              epochs: nextEpochs,
            },
          };
        });
        notifySuccess(`Caché invalidada en O(1) para ámbito "${scope}" (vista previa).`);
        return;
      }

      const res = await adminApi.purgeInfrastructureCache(scope);
      notifySuccess(
        `Caché distribuida purgada (${res.purgedScopes.join(', ')}). Evento registrado en Auditoría.`
      );
      await loadOverview(true);
    } catch (err) {
      notifyError(err instanceof Error ? err.message : 'Error al invalidar caché distribuida.');
    } finally {
      setPurgingScope(null);
    }
  };

  const handleReplayDlq = async (queueKey: string) => {
    setReplayingKey(queueKey);
    try {
      if (!apiOnline || isDemoSession) {
        notifySuccess(`Cola DLQ "${queueKey}" verificada: 0 mensajes pendientes por reencolar.`);
        return;
      }

      const res = await adminApi.replayDeadLetterQueue(queueKey, 25);
      notifySuccess(
        `Replay DLQ "${res.queueKey}": ${res.replayedCount} mensaje(s) reencolados (${res.remainingDlqCount} restantes).`
      );
      await loadOverview(true);
    } catch (err) {
      notifyError(err instanceof Error ? err.message : 'No se pudo ejecutar replay de DLQ.');
    } finally {
      setReplayingKey(null);
    }
  };

  const handleVerifyVoucherQr = async (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = voucherCode.trim();
    if (!trimmed) return;
    setVerifyingQr(true);
    try {
      if (!apiOnline || isDemoSession) {
        const validDemo = trimmed.startsWith('DMGO-V1.');
        setQrResult({
          valid: validDemo,
          reason: validDemo ? 'verified' : 'invalid_signature',
          reservationNumber: validDemo ? trimmed.split('.')[1] ?? 'R-00010204' : null,
          status: validDemo ? 'confirmed' : null,
          maskedTraveler: validDemo ? 'C*** M***' : null,
          offerName: validDemo ? 'Aguas Turquesas de Millpu Full Day' : null,
          departureStartLima: validDemo ? '2026-12-20 07:30' : null,
          travelers: validDemo ? 2 : null,
        });
        return;
      }

      const result = await vouchersApi.verify(trimmed);
      setQrResult(result);
    } catch (err) {
      notifyError(err instanceof Error ? err.message : 'Error al verificar código QR.');
    } finally {
      setVerifyingQr(false);
    }
  };

  const totalDlqMessages = overview.queues.reduce((acc, q) => acc + q.dlqCount, 0);

  return (
    <div className="space-y-8">
      {/* Encabezado Ejecutivo */}
      <div className="hairline-card rounded-2xl p-6 sm:p-8 flex flex-col lg:flex-row lg:items-center justify-between gap-6">
        <div className="space-y-2">
          <div className="flex flex-wrap items-center gap-2.5">
            <span className="text-[10px] font-bold uppercase tracking-[0.2em] text-[#B84A27]">
              Telemetría Distribuida · Spec 016
            </span>
            <span
              className={`inline-flex items-center gap-1.5 px-3 py-0.5 rounded-full border text-[10px] font-bold uppercase tracking-wider ${statusBadgeStyle(
                overview.overallStatus
              )}`}
            >
              <span className="w-1.5 h-1.5 rounded-full bg-current" />
              Estado Global: {statusLabel(overview.overallStatus)}
            </span>
          </div>
          <h1 className="font-editorial text-3xl sm:text-4xl font-medium text-[#12232E]">
            Infraestructura, Caché Redis &amp; Colas RabbitMQ
          </h1>
          <p className="text-xs sm:text-sm text-[#5C6B73] max-w-3xl leading-relaxed">
            Supervisión en vivo de PostgreSQL (fuente única de verdad), métricas e invalidación{' '}
            <code className="font-mono text-[#12232E]">O(1)</code> por épocas en Redis, control de{' '}
            <em>Dead-Letter Queues</em> (<code className="font-mono text-[#12232E]">.dlq</code>) y
            verificador criptográfico de embarque QR.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5 shrink-0">
          <button
            type="button"
            onClick={() => setAutoRefresh((v) => !v)}
            aria-pressed={autoRefresh}
            className={`inline-flex items-center gap-1.5 px-3.5 py-2.5 rounded-xl border text-xs font-bold transition-colors cursor-pointer ${
              autoRefresh
                ? 'bg-[#E7F3EE] border-[#B6DEC9] text-[#15523F]'
                : 'bg-[#FFFCF8] border-[#E5DDD0] text-[#5C6B73]'
            }`}
          >
            <Activity className="w-3.5 h-3.5" />
            {autoRefresh ? 'Auto-sondeo 10s activo' : 'Auto-sondeo pausado'}
          </button>

          <button
            type="button"
            disabled={loading}
            onClick={() => loadOverview(false)}
            className="inline-flex items-center gap-1.5 px-4 py-2.5 rounded-xl bg-[#12232E] hover:bg-[#1D3545] text-[#FFFCF8] text-xs font-bold transition-colors cursor-pointer disabled:opacity-50"
          >
            <RefreshCw className={`w-3.5 h-3.5 ${loading ? 'animate-spin' : ''}`} />
            Actualizar ahora
          </button>
        </div>
      </div>

      {/* Tarjetas de Salud y Latencia de Dependencias */}
      <section aria-label="Salud y latencia de dependencias" className="grid grid-cols-1 md:grid-cols-3 gap-5">
        {[
          { key: 'postgres', dep: overview.dependencies.postgres, icon: Database },
          { key: 'cache', dep: overview.dependencies.cache, icon: Zap },
          { key: 'messaging', dep: overview.dependencies.messaging, icon: Layers },
        ].map(({ key, dep, icon: Icon }) => (
          <article key={key} className="hairline-card rounded-2xl p-5 space-y-4">
            <div className="flex items-start justify-between gap-3">
              <div className="flex items-center gap-3">
                <span className="w-10 h-10 rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] text-[#12232E] flex items-center justify-center shrink-0">
                  <Icon className="w-5 h-5 text-[#B84A27]" />
                </span>
                <div>
                  <h2 className="font-semibold text-sm text-[#12232E]">{dep.name}</h2>
                  <span className="text-[11px] font-mono text-[#5C6B73]">
                    Proveedor: {dep.provider}
                  </span>
                </div>
              </div>
              <span
                className={`px-2.5 py-0.5 rounded-full border text-[10px] font-bold uppercase tracking-wider ${statusBadgeStyle(
                  dep.status
                )}`}
              >
                {statusLabel(dep.status)}
              </span>
            </div>

            <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] px-4 py-3 flex items-baseline justify-between">
              <span className="text-[11px] uppercase tracking-wider font-semibold text-[#5C6B73]">
                Latencia medida
              </span>
              <strong className="font-mono text-xl font-bold text-[#12232E] tabular-nums">
                {dep.latencyMs.toFixed(2)} ms
              </strong>
            </div>

            {dep.detail && (
              <p className="text-xs text-[#5C6B73] leading-relaxed">{dep.detail}</p>
            )}
          </article>
        ))}
      </section>

      {/* Telemetría de Caché Distribuida + Purga O(1) por Épocas */}
      <section className="hairline-card rounded-2xl p-6 sm:p-7 space-y-6">
        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-4 pb-5 border-b border-[#E5DDD0]">
          <div className="space-y-1">
            <span className="text-[10px] font-bold uppercase tracking-[0.18em] text-[#1B5E4A]">
              Cumplimiento RP06 · Solo Lecturas Descriptivas Públicas
            </span>
            <h2 className="font-editorial text-2xl font-medium text-[#12232E]">
              Métricas de Caché ({overview.cache.provider}) e Invalidación Atómica
            </h2>
            <p className="text-xs text-[#5C6B73]">
              Prefijo activo: <code className="font-mono text-[#12232E]">{overview.cache.instancePrefix}</code>{' '}
              · TTL descriptivo: <strong className="text-[#12232E]">{overview.cache.ttlSeconds}s</strong>{' '}
              · Última lectura: {formatLimaDateTime(overview.observedAtUtc)}
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            {(
              [
                { scope: 'all', label: 'Purgar Toda la Caché' },
                { scope: 'catalog', label: 'Purgar Catálogo' },
                { scope: 'hotels', label: 'Purgar Hoteles' },
                { scope: 'mobility', label: 'Purgar Movilidad' },
              ] as const
            ).map(({ scope, label }) => (
              <button
                key={scope}
                type="button"
                disabled={purgingScope !== null}
                onClick={() => handlePurgeCache(scope)}
                className={`inline-flex items-center gap-1.5 px-3.5 py-2 rounded-xl text-xs font-bold transition-colors cursor-pointer disabled:opacity-50 ${
                  scope === 'all'
                    ? 'bg-[#B84A27] hover:bg-[#943618] text-white'
                    : 'bg-[#FAF7F2] hover:border-[#B84A27] border border-[#E5DDD0] text-[#12232E]'
                }`}
              >
                <Trash2 className="w-3.5 h-3.5" />
                {purgingScope === scope ? 'Purgando...' : label}
              </button>
            ))}
          </div>
        </div>

        <div className="grid grid-cols-2 sm:grid-cols-3 lg:grid-cols-6 gap-4">
          <div className="rounded-xl bg-[#12232E] text-[#FFFCF8] p-4 space-y-1">
            <span className="text-[10px] uppercase tracking-wider text-[#F0BC5E] font-bold block">
              Cache Hit Ratio
            </span>
            <strong className="font-mono text-2xl font-bold tabular-nums block">
              {overview.cache.hitRatioPercent.toFixed(1)}%
            </strong>
          </div>
          <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-4 space-y-1">
            <span className="text-[10px] uppercase tracking-wider text-[#5C6B73] font-bold block">
              Cache Hits
            </span>
            <strong className="font-mono text-2xl font-bold text-[#15523F] tabular-nums block">
              {overview.cache.hits}
            </strong>
          </div>
          <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-4 space-y-1">
            <span className="text-[10px] uppercase tracking-wider text-[#5C6B73] font-bold block">
              Cache Misses
            </span>
            <strong className="font-mono text-2xl font-bold text-[#12232E] tabular-nums block">
              {overview.cache.misses}
            </strong>
          </div>
          <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-4 space-y-1">
            <span className="text-[10px] uppercase tracking-wider text-[#5C6B73] font-bold block">
              Escrituras
            </span>
            <strong className="font-mono text-2xl font-bold text-[#12232E] tabular-nums block">
              {overview.cache.writes}
            </strong>
          </div>
          <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-4 space-y-1">
            <span className="text-[10px] uppercase tracking-wider text-[#5C6B73] font-bold block">
              Invalidaciones
            </span>
            <strong className="font-mono text-2xl font-bold text-[#B84A27] tabular-nums block">
              {overview.cache.invalidations}
            </strong>
          </div>
          <div className="rounded-xl bg-[#FAF7F2] border border-[#E5DDD0] p-4 space-y-1">
            <span className="text-[10px] uppercase tracking-wider text-[#5C6B73] font-bold block">
              Fallbacks (Fail-Open)
            </span>
            <strong className="font-mono text-2xl font-bold text-[#12232E] tabular-nums block">
              {overview.cache.fallbacks}
            </strong>
          </div>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 pt-1">
          {(['catalog', 'hotels', 'mobility'] as const).map((scopeKey) => (
            <div
              key={scopeKey}
              className="rounded-xl border border-[#E5DDD0] bg-[#FFFCF8] px-4 py-3 flex items-center justify-between"
            >
              <div>
                <span className="text-[10px] font-bold uppercase tracking-wider text-[#5C6B73] block">
                  Epoch vigente · {scopeKey}
                </span>
                <code className="text-xs font-mono text-[#12232E]">
                  {overview.cache.instancePrefix}
                  {scopeKey}:epoch
                </code>
              </div>
              <span className="px-3 py-1 rounded-lg bg-[#F3EDE2] font-mono text-sm font-bold text-[#12232E]">
                e{overview.cache.epochs[scopeKey] ?? 0}
              </span>
            </div>
          ))}
        </div>
      </section>

      {/* Monitor de Colas Durables RabbitMQ y Replay de DLQ */}
      <section className="hairline-card rounded-2xl p-6 sm:p-7 space-y-5">
        <div className="flex flex-wrap items-center justify-between gap-4 pb-4 border-b border-[#E5DDD0]">
          <div className="space-y-1">
            <span className="text-[10px] font-bold uppercase tracking-[0.18em] text-[#B84A27]">
              Outbox Transaccional &amp; Topología AMQP Durable
            </span>
            <h2 className="font-editorial text-2xl font-medium text-[#12232E]">
              Tuberías Asíncronas y Dead-Letter Queues (DLQ)
            </h2>
          </div>

          <span
            className={`inline-flex items-center gap-1.5 px-3 py-1 rounded-full border text-xs font-bold ${
              totalDlqMessages > 0
                ? 'bg-[#FBECE9] border-[#EABCB3] text-[#8E2B17]'
                : 'bg-[#E7F3EE] border-[#B6DEC9] text-[#15523F]'
            }`}
          >
            {totalDlqMessages > 0 ? (
              <>
                <AlertTriangle className="w-3.5 h-3.5" />
                {totalDlqMessages} mensaje(s) en DLQ requieren atención
              </>
            ) : (
              <>
                <CheckCircle2 className="w-3.5 h-3.5" />
                0 mensajes retenidos en DLQ
              </>
            )}
          </span>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse text-xs">
            <thead>
              <tr className="border-b border-[#E5DDD0] text-[10px] font-bold uppercase tracking-wider text-[#5C6B73]">
                <th className="py-3 pr-4">Tubería / Cola Primaria</th>
                <th className="py-3 px-3 text-center">Consumidores</th>
                <th className="py-3 px-3 text-center">Listos (Ready)</th>
                <th className="py-3 px-3 text-center">Diferidos (.delay)</th>
                <th className="py-3 px-3 text-center">Reintento (.retry)</th>
                <th className="py-3 px-3 text-center">DLQ (.dlq)</th>
                <th className="py-3 pl-4 text-right">Acción DLQ</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#E5DDD0]/70">
              {overview.queues.map((q) => (
                <tr key={q.key} className="hover:bg-[#FAF7F2]/70 transition-colors">
                  <td className="py-3.5 pr-4">
                    <strong className="text-[#12232E] block font-semibold">{q.displayName}</strong>
                    <code className="text-[11px] font-mono text-[#5C6B73]">
                      {q.primaryQueue} ({q.routingKey})
                    </code>
                  </td>
                  <td className="py-3.5 px-3 text-center font-mono font-semibold text-[#15523F]">
                    {q.consumerCount}
                  </td>
                  <td className="py-3.5 px-3 text-center font-mono font-bold text-[#12232E]">
                    {q.readyCount}
                  </td>
                  <td className="py-3.5 px-3 text-center font-mono text-[#5C6B73]">
                    {q.delayedQueue ? (
                      <span className="px-2 py-0.5 rounded-md bg-[#FBF4E4] text-[#855814] font-bold">
                        {q.delayedCount}
                      </span>
                    ) : (
                      '—'
                    )}
                  </td>
                  <td className="py-3.5 px-3 text-center font-mono font-semibold text-[#855814]">
                    {q.retryCount}
                  </td>
                  <td className="py-3.5 px-3 text-center font-mono">
                    <span
                      className={`px-2.5 py-0.5 rounded-full font-bold ${
                        q.dlqCount > 0
                          ? 'bg-[#FBECE9] text-[#8E2B17] border border-[#EABCB3]'
                          : 'bg-[#E7F3EE] text-[#15523F]'
                      }`}
                    >
                      {q.dlqCount}
                    </span>
                  </td>
                  <td className="py-3.5 pl-4 text-right">
                    <button
                      type="button"
                      disabled={replayingKey !== null}
                      onClick={() => handleReplayDlq(q.key)}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg border border-[#E5DDD0] bg-[#FFFCF8] hover:border-[#B84A27] text-[#12232E] font-bold transition-colors cursor-pointer disabled:opacity-45"
                    >
                      <RotateCcw
                        className={`w-3.5 h-3.5 text-[#B84A27] ${
                          replayingKey === q.key ? 'animate-spin' : ''
                        }`}
                      />
                      Reencolar DLQ
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {/* Verificador Criptográfico de Embarque QR (HMAC-SHA256) */}
      <section className="hairline-card rounded-2xl p-6 sm:p-7 space-y-5">
        <div className="flex items-center gap-3">
          <span className="w-10 h-10 rounded-xl bg-[#12232E] text-[#F0BC5E] flex items-center justify-center shrink-0">
            <QrCode className="w-5 h-5" />
          </span>
          <div>
            <span className="text-[10px] font-bold uppercase tracking-[0.18em] text-[#1B5E4A] block">
              Control de Embarque en Ruta · Firma HMAC-SHA256
            </span>
            <h2 className="font-editorial text-2xl font-medium text-[#12232E]">
              Verificador Oficial de Voucher QR
            </h2>
          </div>
        </div>

        <form onSubmit={handleVerifyVoucherQr} className="flex flex-col sm:flex-row gap-3">
          <input
            type="text"
            value={voucherCode}
            onChange={(e) => setVoucherCode(e.target.value)}
            placeholder="Pega o escanea el código QR firmado (ej. DMGO-V1.R-12345678....)"
            aria-label="Código QR firmado del voucher"
            className="flex-1 rounded-xl border border-[#D8CCBA] bg-[#FFFCF8] px-4 py-2.5 text-xs font-mono text-[#12232E] focus:outline-none focus:border-[#B84A27]"
          />
          <button
            type="submit"
            disabled={verifyingQr || !voucherCode.trim()}
            className="inline-flex items-center justify-center gap-2 px-5 py-2.5 rounded-xl bg-[#15523F] hover:bg-[#1B5E4A] text-white text-xs font-bold transition-colors cursor-pointer disabled:opacity-50"
          >
            <ShieldCheck className="w-4 h-4" />
            {verifyingQr ? 'Verificando firma...' : 'Validar Autenticidad QR'}
          </button>
        </form>

        {qrResult && (
          <div
            className={`rounded-xl border p-4 text-xs space-y-2 ${
              qrResult.valid
                ? 'bg-[#E7F3EE]/75 border-[#B6DEC9] text-[#12232E]'
                : 'bg-[#FBECE9]/80 border-[#EABCB3] text-[#8E2B17]'
            }`}
          >
            <div className="flex flex-wrap items-center justify-between gap-2">
              <strong className="text-sm font-bold flex items-center gap-1.5">
                {qrResult.valid ? (
                  <>
                    <CheckCircle2 className="w-4 h-4 text-[#15523F]" />
                    Firma HMAC-SHA256 Auténtica · Embarque Autorizado
                  </>
                ) : (
                  <>
                    <AlertTriangle className="w-4 h-4 text-[#8E2B17]" />
                    Código QR Rechazado ({qrResult.reason})
                  </>
                )}
              </strong>
              {qrResult.reservationNumber && (
                <span className="font-mono font-bold">Orden #{qrResult.reservationNumber}</span>
              )}
            </div>

            {qrResult.valid && (
              <div className="grid grid-cols-1 sm:grid-cols-4 gap-3 pt-1 text-[#12232E]">
                <div>
                  <span className="text-[10px] uppercase text-[#5C6B73] block">Titular (PII Protegido)</span>
                  <strong>{qrResult.maskedTraveler}</strong>
                </div>
                <div>
                  <span className="text-[10px] uppercase text-[#5C6B73] block">Experiencia</span>
                  <strong>{qrResult.offerName}</strong>
                </div>
                <div>
                  <span className="text-[10px] uppercase text-[#5C6B73] block">Salida (Hora Perú)</span>
                  <strong>{qrResult.departureStartLima}</strong>
                </div>
                <div>
                  <span className="text-[10px] uppercase text-[#5C6B73] block">Pasajeros / Estado</span>
                  <strong>
                    {qrResult.travelers} viaj. · {qrResult.status?.toUpperCase()}
                  </strong>
                </div>
              </div>
            )}
          </div>
        )}
      </section>
    </div>
  );
};
