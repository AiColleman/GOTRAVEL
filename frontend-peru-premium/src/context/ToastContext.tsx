import React, { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import { AlertCircle, Check, CheckCircle2, Copy, Info, X } from 'lucide-react';
import { ProblemDetailsError } from '../api/httpClient';

export type ToastKind = 'success' | 'error' | 'info';

export interface ToastMessage {
  id: string;
  kind: ToastKind;
  title: string;
  detail?: string;
  traceId?: string;
}

interface ToastContextValue {
  notifySuccess: (title: string, detail?: string) => void;
  notifyInfo: (title: string, detail?: string) => void;
  notifyError: (error: unknown, fallbackTitle?: string) => void;
}

const ToastContext = createContext<ToastContextValue | null>(null);

export const ToastProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const [toasts, setToasts] = useState<ToastMessage[]>([]);
  const [copiedId, setCopiedId] = useState<string | null>(null);
  const timersRef = useRef<Map<string, number>>(new Map());

  const clearTimer = useCallback((id: string) => {
    const existing = timersRef.current.get(id);
    if (existing !== undefined) {
      window.clearTimeout(existing);
      timersRef.current.delete(id);
    }
  }, []);

  const dismiss = useCallback(
    (id: string) => {
      clearTimer(id);
      setToasts((prev) => prev.filter((item) => item.id !== id));
    },
    [clearTimer]
  );

  const scheduleDismiss = useCallback(
    (id: string, delayMs = 5500) => {
      clearTimer(id);
      const timer = window.setTimeout(() => dismiss(id), delayMs);
      timersRef.current.set(id, timer);
    },
    [clearTimer, dismiss]
  );

  useEffect(() => {
    const timers = timersRef.current;
    return () => {
      timers.forEach((timer) => window.clearTimeout(timer));
      timers.clear();
    };
  }, []);

  const pushToast = useCallback(
    (toast: Omit<ToastMessage, 'id'>) => {
      const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
      setToasts((prev) => [...prev.slice(-3), { ...toast, id }]);
      scheduleDismiss(id, toast.kind === 'error' ? 7500 : 5200);
    },
    [scheduleDismiss]
  );

  const notifySuccess = useCallback(
    (title: string, detail?: string) => pushToast({ kind: 'success', title, detail }),
    [pushToast]
  );

  const notifyInfo = useCallback(
    (title: string, detail?: string) => pushToast({ kind: 'info', title, detail }),
    [pushToast]
  );

  const notifyError = useCallback(
    (error: unknown, fallbackTitle = 'Operación no completada') => {
      if (error instanceof ProblemDetailsError) {
        const fieldDetail = error.problem.errors?.length
          ? error.problem.errors.map((e) => `${e.field}: ${e.message}`).join(' · ')
          : undefined;
        pushToast({
          kind: 'error',
          title: error.problem.title || fallbackTitle,
          detail: fieldDetail ? `${error.problem.detail} (${fieldDetail})` : error.problem.detail,
          traceId: error.problem.traceId,
        });
        return;
      }

      if (error instanceof Error) {
        pushToast({ kind: 'error', title: fallbackTitle, detail: error.message });
        return;
      }

      pushToast({
        kind: 'error',
        title: fallbackTitle,
        detail: 'Verifica la disponibilidad de la API o intenta nuevamente.',
      });
    },
    [pushToast]
  );

  const handleCopyTrace = async (id: string, traceId: string) => {
    try {
      await navigator.clipboard.writeText(traceId);
      setCopiedId(id);
      window.setTimeout(() => setCopiedId((prev) => (prev === id ? null : prev)), 1800);
    } catch {
      // Ignora si el navegador restringe el portapapeles
    }
  };

  return (
    <ToastContext.Provider value={{ notifySuccess, notifyInfo, notifyError }}>
      {children}
      <aside
        aria-label="Notificaciones del sistema"
        aria-live="polite"
        className="fixed top-36 sm:top-24 right-4 sm:right-6 z-50 flex flex-col gap-2.5 w-[min(400px,calc(100vw-2rem))] pointer-events-none"
      >
        {toasts.map((t) => (
          <div
            key={t.id}
            role={t.kind === 'error' ? 'alert' : 'status'}
            onMouseEnter={() => clearTimer(t.id)}
            onMouseLeave={() => scheduleDismiss(t.id, 3200)}
            className={`animate-toast pointer-events-auto rounded-2xl border p-4 shadow-2xl backdrop-blur-md flex items-start gap-3 transition-all ${
              t.kind === 'error'
                ? 'bg-[#FFF5F3]/98 border-[#E8B4A6] text-[#6E1F0D]'
                : t.kind === 'success'
                  ? 'bg-[#F3FAF7]/98 border-[#B6DEC9] text-[#123F31]'
                  : 'bg-[#FFFCF8]/98 border-[#E5DDD0] text-[#12232E]'
            }`}
          >
            {t.kind === 'error' ? (
              <AlertCircle className="w-5 h-5 text-[#B84A27] shrink-0 mt-0.5" />
            ) : t.kind === 'success' ? (
              <CheckCircle2 className="w-5 h-5 text-[#1B5E4A] shrink-0 mt-0.5" />
            ) : (
              <Info className="w-5 h-5 text-[#C89B54] shrink-0 mt-0.5" />
            )}

            <div className="flex-1 min-w-0">
              <p className="font-semibold text-xs leading-snug">{t.title}</p>
              {t.detail && <p className="text-xs opacity-85 mt-1 leading-relaxed">{t.detail}</p>}
              {t.traceId && t.traceId !== 'local' && (
                <div className="mt-1.5 flex items-center gap-2">
                  <p className="font-mono text-[10px] opacity-65 truncate">ID: {t.traceId}</p>
                  <button
                    type="button"
                    onClick={() => void handleCopyTrace(t.id, t.traceId!)}
                    className="inline-flex items-center gap-1 text-[10px] font-semibold opacity-75 hover:opacity-100 cursor-pointer shrink-0"
                  >
                    {copiedId === t.id ? (
                      <>
                        <Check className="w-3 h-3" />
                        Copiado
                      </>
                    ) : (
                      <>
                        <Copy className="w-3 h-3" />
                        Copiar
                      </>
                    )}
                  </button>
                </div>
              )}
            </div>

            <button
              type="button"
              onClick={() => dismiss(t.id)}
              aria-label="Cerrar notificación"
              className="opacity-60 hover:opacity-100 cursor-pointer p-1 rounded-lg hover:bg-black/5 transition-colors"
            >
              <X className="w-4 h-4" />
            </button>
          </div>
        ))}
      </aside>
    </ToastContext.Provider>
  );
};

export function useToast(): ToastContextValue {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error('useToast debe utilizarse dentro de ToastProvider.');
  return ctx;
}
