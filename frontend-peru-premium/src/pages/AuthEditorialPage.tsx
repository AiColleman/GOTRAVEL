import React, { useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  ArrowRight,
  Eye,
  EyeOff,
  KeyRound,
  LayoutDashboard,
  MailCheck,
  MapPin,
  Sparkles,
  UserRound,
} from 'lucide-react';
import { authApi } from '../api/services';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { PERU_ASSETS } from '../lib/peruCatalog';
import { GoogleMark, PeruPhoto } from '../components/ui/EditorialPrimitives';
import type { AuthSessionDto } from '../types/api';

type AuthViewMode = 'login' | 'register' | 'verify' | 'forgot' | 'reset';

// Deduplica el intercambio OAuth 2.0 (code + state de un solo uso) ante el doble montaje de React StrictMode en desarrollo.
const inflightGoogleCallbacks = new Map<string, Promise<AuthSessionDto>>();

export const AuthEditorialPage: React.FC = () => {
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();
  const {
    login,
    register,
    completeOAuthSession,
    refreshSession,
    loginDemoRole,
    user,
    apiOnline,
    updateLocalUser,
  } = useAuth();
  const { notifyError, notifySuccess } = useToast();

  const rawMode = (searchParams.get('mode') ?? 'login') as AuthViewMode;
  const mode: AuthViewMode = ['login', 'register', 'verify', 'forgot', 'reset'].includes(rawMode)
    ? rawMode
    : 'login';
  const returnTo = searchParams.get('returnTo') || '/cuenta';
  const oauthCode = searchParams.get('code');
  const oauthState = searchParams.get('state');
  const oauthSuccess = searchParams.get('oauthSuccess');
  const oauthError = searchParams.get('oauthError') || searchParams.get('error');

  React.useEffect(() => {
    if (!oauthError) return;
    const message =
      oauthError === 'google_oauth_not_configured'
        ? 'Falta configurar GoogleOAuth:ClientId y GoogleOAuth:ClientSecret en el backend (appsettings.Local.json).'
        : oauthError === 'access_denied'
          ? 'Cancelaste el inicio de sesión con Google.'
          : `No se pudo iniciar sesión con Google (${oauthError}).`;
    notifyError(new Error(message), 'Google OAuth 2.0');
    const cleaned = new URLSearchParams(searchParams);
    cleaned.delete('oauthError');
    cleaned.delete('error');
    setSearchParams(cleaned, { replace: true });
  }, [oauthError, notifyError, searchParams, setSearchParams]);

  React.useEffect(() => {
    if (oauthSuccess !== '1') return;
    let active = true;
    (async () => {
      setSubmitting(true);
      try {
        const refreshed = await refreshSession();
        if (active && refreshed) {
          notifySuccess(`¡Autenticado con Google como ${refreshed.user.fullName}!`);
          navigate(refreshed.user.role === 'admin' ? '/admin/reportes' : returnTo, {
            replace: true,
          });
        }
      } finally {
        if (active) setSubmitting(false);
      }
    })();
    return () => {
      active = false;
    };
  }, [oauthSuccess, refreshSession, navigate, notifySuccess, returnTo]);

  React.useEffect(() => {
    if (!oauthCode || !oauthState) return;
    let active = true;
    const key = `${oauthCode}::${oauthState}`;
    let pending = inflightGoogleCallbacks.get(key);
    if (!pending) {
      pending = authApi.googleCallback(oauthCode, oauthState);
      inflightGoogleCallbacks.set(key, pending);
    }

    (async () => {
      setSubmitting(true);
      try {
        const sess = await pending;
        if (!active) return;
        completeOAuthSession(sess);
        notifySuccess(`¡Autenticado con Google como ${sess.user.fullName}!`);
        navigate(sess.user.role === 'admin' ? '/admin/reportes' : returnTo, { replace: true });
      } catch (err) {
        inflightGoogleCallbacks.delete(key);
        const refreshed = await refreshSession();
        if (active && refreshed) {
          notifySuccess(`¡Sesión iniciada como ${refreshed.user.fullName}!`);
          navigate(refreshed.user.role === 'admin' ? '/admin/reportes' : returnTo, {
            replace: true,
          });
          return;
        }
        if (active) notifyError(err, 'No se pudo completar el acceso con Google OAuth 2.0');
      } finally {
        if (active) setSubmitting(false);
      }
    })();
    return () => {
      active = false;
    };
  }, [oauthCode, oauthState, completeOAuthSession, refreshSession, navigate, notifyError, notifySuccess, returnTo]);

  const [email, setEmail] = useState(user?.email ?? '');
  const [password, setPassword] = useState('');
  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [token, setToken] = useState(searchParams.get('token') ?? '');
  const [newPassword, setNewPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [submitting, setSubmitting] = useState(false);

  const urlTokenParam = searchParams.get('token');
  React.useEffect(() => {
    if (urlTokenParam) {
      setToken(urlTokenParam);
    }
  }, [urlTokenParam]);

  const passwordStrength =
    (password.length >= 8 ? 1 : 0) +
    (/[A-Z]/.test(password) ? 1 : 0) +
    (/[0-9]/.test(password) ? 1 : 0) +
    (/[^A-Za-z0-9]/.test(password) ? 1 : 0);

  const switchMode = (next: AuthViewMode) => {
    const params = new URLSearchParams(searchParams);
    params.set('mode', next);
    setSearchParams(params);
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setSubmitting(true);
    try {
      if (mode === 'login') {
        const sess = await login({ email: email.trim(), password });
        notifySuccess(`¡Bienvenido, ${sess.user.fullName}!`);
        navigate(sess.user.role === 'admin' ? '/admin/reportes' : returnTo);
      } else if (mode === 'register') {
        const sess = await register({
          email: email.trim(),
          password,
          fullName: fullName.trim(),
          phone: phone.trim() || null,
        });
        notifySuccess(
          'Cuenta creada en DMGOTRAVEL',
          'Verifica tu correo electrónico para habilitar reservas.'
        );
        if (!sess.user.emailVerified) {
          switchMode('verify');
        } else {
          navigate(returnTo);
        }
      } else if (mode === 'verify') {
        await authApi.verifyEmail(token.trim());
        updateLocalUser({ emailVerified: true });
        notifySuccess('Correo verificado exitosamente', 'Ya puedes generar reservas.');
        navigate(returnTo);
      } else if (mode === 'forgot') {
        await authApi.forgotPassword(email.trim());
        notifySuccess('Enlace solicitado', 'Ingresa el token recibido para restablecer tu clave.');
        switchMode('reset');
      } else if (mode === 'reset') {
        await authApi.resetPassword(token.trim(), newPassword);
        notifySuccess('Contraseña actualizada', 'Inicia sesión con tu nueva clave.');
        switchMode('login');
      }
    } catch (err) {
      notifyError(err, 'No se pudo completar la operación');
    } finally {
      setSubmitting(false);
    }
  };

  const handleDevToken = async () => {
    const targetEmail = email.trim() || user?.email;
    if (!targetEmail) return;
    try {
      const res =
        mode === 'verify'
          ? await authApi.devGetVerificationToken(targetEmail)
          : await authApi.devGetPasswordResetToken(targetEmail);
      setToken(res.token);
      notifySuccess('Token de desarrollo obtenido');
    } catch (err) {
      notifyError(err, 'Token dev no disponible');
    }
  };

  const handleDemoQuickAccess = async (role: 'client' | 'admin') => {
    if (apiOnline === true) {
      setSubmitting(true);
      try {
        const realCreds =
          role === 'admin'
            ? { email: 'admin@dmgotravel.com', password: 'Admin-DMGo-2026!' }
            : { email: 'cliente@example.test', password: 'Clave-ficticia-123' };
        const realSess = await login(realCreds);
        notifySuccess(
          `Sesión real conectada (${role === 'admin' ? 'Administrador' : 'Viajero'})`,
          `Conectado a PostgreSQL como ${realSess.user.fullName}`
        );
        navigate(role === 'admin' ? '/admin/reportes' : returnTo);
        return;
      } catch {
        // Si el backend no respondió o aún no tiene la cuenta semilla, cae limpiamente a vista previa
      } finally {
        setSubmitting(false);
      }
    }

    const sess = loginDemoRole(role);
    notifySuccess(
      `Sesión vista previa iniciada (${role === 'admin' ? 'Administrador' : 'Viajero'})`,
      `Activo como ${sess.user.fullName} (datos de demostración)`
    );
    navigate(role === 'admin' ? '/admin/reportes' : returnTo);
  };

  return (
    <div className="min-h-[calc(100vh-5rem)] grid grid-cols-1 lg:grid-cols-12 bg-[#FAF7F2]">
      {/* Fotografía Editorial Izquierda fija al alto completo bajo el header sticky (80px) */}
      <div className="hidden lg:block lg:col-span-6 relative bg-[#12232E]">
        <div className="sticky top-20 h-[calc(100vh-5rem)] min-h-[520px] relative overflow-hidden">
          <PeruPhoto
            src={PERU_ASSETS.peruHero}
            alt="Machu Picchu, Cusco"
            category="package"
            hintText="Machu Picchu Cusco"
            loading="eager"
            className="absolute inset-0 w-full h-full object-cover object-center"
          />
          <div className="absolute inset-0 bg-gradient-to-t from-[#0B1720]/90 via-[#0B1720]/35 to-transparent" />
          <div className="absolute inset-x-0 bottom-0 px-10 pt-10 pb-12 xl:px-12 xl:pt-12 xl:pb-14 text-[#FAF7F2] space-y-3">
            <h2 className="font-editorial text-4xl xl:text-5xl font-medium leading-tight">
              Cada gran historia en el Perú empieza con un primer paso.
            </h2>
            <p className="text-sm text-[#FAF7F2]/85 max-w-md leading-relaxed">
              Gestiona tus reservas, pagos verificados en Soles y datos de viaje desde un solo lugar.
            </p>
            <span className="inline-flex items-center gap-1.5 text-xs text-[#C89B54] pt-1">
              <MapPin className="w-3.5 h-3.5" />
              Santuario Histórico de Machu Picchu · Cusco
            </span>
          </div>
        </div>
      </div>

      {/* Formulario Derecho alineado arriba para mantener fijos título y selector */}
      <div className="lg:col-span-6 flex items-start justify-center px-4 sm:px-10 pt-8 sm:pt-10 pb-12 bg-[#FAF7F2]">
        <div className="w-full max-w-md space-y-5">
          <div className="space-y-1">
            <h1 className="font-editorial text-3xl sm:text-4xl font-medium text-[#12232E]">
              {mode === 'login' && 'Qué bueno verte de nuevo'}
              {mode === 'register' && 'Crea tu cuenta de viajero'}
              {mode === 'verify' && 'Verifica tu correo'}
              {mode === 'forgot' && 'Recupera tu contraseña'}
              {mode === 'reset' && 'Define tu nueva clave'}
            </h1>
            <p className="text-xs text-[#5C6B73]">
              {mode === 'login' && 'Ingresa para consultar tus reservas, pagos y comprobantes.'}
              {mode === 'register' && 'Regístrate en segundos para reservar tours y hoteles aliados.'}
              {mode === 'verify' && 'Confirma tu dirección de correo para activar tus reservas.'}
              {mode === 'forgot' && 'Te enviaremos un código único para restablecer tu acceso.'}
              {mode === 'reset' && 'Elige una contraseña segura de al menos 8 caracteres.'}
            </p>
          </div>

          {/* Selector Login / Registro */}
          {(mode === 'login' || mode === 'register') && (
            <div
              role="group"
              aria-label="Modo de acceso"
              className="grid grid-cols-2 p-1 rounded-xl bg-[#F3EDE2] border border-[#E5DDD0]"
            >
              <button
                type="button"
                aria-pressed={mode === 'login'}
                onClick={() => switchMode('login')}
                className={`py-2 rounded-lg text-xs font-bold transition-colors cursor-pointer ${
                  mode === 'login'
                    ? 'bg-[#FFFCF8] text-[#12232E] shadow-xs'
                    : 'text-[#5C6B73] hover:text-[#12232E]'
                }`}
              >
                Iniciar Sesión
              </button>
              <button
                type="button"
                aria-pressed={mode === 'register'}
                onClick={() => switchMode('register')}
                className={`py-2 rounded-lg text-xs font-bold transition-colors cursor-pointer ${
                  mode === 'register'
                    ? 'bg-[#FFFCF8] text-[#12232E] shadow-xs'
                    : 'text-[#5C6B73] hover:text-[#12232E]'
                }`}
              >
                Registrarme
              </button>
            </div>
          )}

          <form onSubmit={handleSubmit} className="hairline-card rounded-2xl p-6 sm:p-7 space-y-4">
            {mode === 'register' && (
              <>
                <div>
                  <label
                    htmlFor="auth-fullname"
                    className="block text-[11px] font-bold text-[#12232E] mb-1.5"
                  >
                    Nombre completo
                  </label>
                  <input
                    id="auth-fullname"
                    type="text"
                    autoComplete="name"
                    required
                    value={fullName}
                    onChange={(e) => setFullName(e.target.value)}
                    placeholder="Valeria Quispe Mendoza"
                    className="w-full px-3.5 py-2.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs"
                  />
                </div>
                <div>
                  <label
                    htmlFor="auth-phone"
                    className="block text-[11px] font-bold text-[#12232E] mb-1.5"
                  >
                    Teléfono (opcional)
                  </label>
                  <input
                    id="auth-phone"
                    type="tel"
                    autoComplete="tel"
                    value={phone}
                    onChange={(e) => setPhone(e.target.value)}
                    placeholder="+51 987 654 321"
                    className="w-full px-3.5 py-2.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs"
                  />
                </div>
              </>
            )}

            {(mode === 'login' || mode === 'register' || mode === 'forgot') && (
              <div>
                <label
                  htmlFor="auth-email"
                  className="block text-[11px] font-bold text-[#12232E] mb-1.5"
                >
                  Correo electrónico
                </label>
                <input
                  id="auth-email"
                  type="email"
                  autoComplete="email"
                  required
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="viajero@correo.pe"
                  className="w-full px-3.5 py-2.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs"
                />
              </div>
            )}

            {(mode === 'login' || mode === 'register') && (
              <div>
                <div className="flex items-center justify-between mb-1.5">
                  <label
                    htmlFor="auth-password"
                    className="text-[11px] font-bold text-[#12232E]"
                  >
                    Contraseña
                  </label>
                  {mode === 'login' && (
                    <button
                      type="button"
                      onClick={() => switchMode('forgot')}
                      className="text-[11px] font-semibold text-[#B84A27] hover:underline cursor-pointer"
                    >
                      ¿Olvidaste tu clave?
                    </button>
                  )}
                </div>
                <div className="relative">
                  <input
                    id="auth-password"
                    type={showPassword ? 'text' : 'password'}
                    autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
                    required
                    minLength={8}
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder="Mínimo 8 caracteres"
                    className="w-full pl-3.5 pr-11 py-2.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs"
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword((s) => !s)}
                    aria-label={showPassword ? 'Ocultar contraseña' : 'Mostrar contraseña'}
                    aria-pressed={showPassword}
                    className="absolute right-1.5 top-1/2 -translate-y-1/2 w-8 h-8 rounded-lg flex items-center justify-center text-[#5C6B73] hover:text-[#12232E] hover:bg-[#EFE8DC]/70 transition-colors cursor-pointer"
                  >
                    {showPassword ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
                  </button>
                </div>

                {mode === 'register' && password.length > 0 && (
                  <div className="mt-2 space-y-1">
                    <div className="h-1.5 rounded-full bg-[#F3EDE2] overflow-hidden">
                      <div
                        className="h-full bg-[#1B5E4A] transition-all"
                        style={{ width: `${(passwordStrength / 4) * 100}%` }}
                      />
                    </div>
                    <span className="text-[10px] text-[#5C6B73]">
                      Fortaleza: {passwordStrength >= 3 ? 'Alta' : passwordStrength === 2 ? 'Media' : 'Básica'}
                    </span>
                  </div>
                )}
              </div>
            )}

            {(mode === 'verify' || mode === 'reset') && (
              <div className="space-y-3">
                <div>
                  <label
                    htmlFor="auth-otp-token"
                    className="block text-[11px] font-bold text-[#12232E] mb-1.5"
                  >
                    Código de verificación de un solo uso
                  </label>
                  <input
                    id="auth-otp-token"
                    type="text"
                    autoComplete="one-time-code"
                    required
                    value={token}
                    onChange={(e) => setToken(e.target.value)}
                    placeholder="Pega aquí el token enviado a tu correo"
                    className="w-full px-3.5 py-2.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs font-mono"
                  />
                </div>

                {mode === 'reset' && (
                  <div>
                    <label
                      htmlFor="auth-new-password"
                      className="block text-[11px] font-bold text-[#12232E] mb-1.5"
                    >
                      Nueva contraseña
                    </label>
                    <input
                      id="auth-new-password"
                      type="password"
                      autoComplete="new-password"
                      required
                      minLength={8}
                      value={newPassword}
                      onChange={(e) => setNewPassword(e.target.value)}
                      placeholder="Mínimo 8 caracteres"
                      className="w-full px-3.5 py-2.5 rounded-xl border border-[#E5DDD0] bg-[#FAF7F2] text-xs"
                    />
                  </div>
                )}

                {import.meta.env.DEV && (
                  <div className="flex flex-wrap gap-2">
                    <button
                      type="button"
                      onClick={() => void handleDevToken()}
                      className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-[#F3EDE2] text-[11px] font-bold text-[#12232E] cursor-pointer"
                    >
                      <KeyRound className="w-3.5 h-3.5 text-[#B84A27]" />
                      Obtener Token Dev
                    </button>
                    {mode === 'verify' && (
                      <button
                        type="button"
                        onClick={() => void authApi.resendVerification().then(() => notifySuccess('Reenviado'))}
                        className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-[#E7F3EE] text-[11px] font-bold text-[#1B5E4A] cursor-pointer"
                      >
                        <MailCheck className="w-3.5 h-3.5" />
                        Reenviar verificación
                      </button>
                    )}
                  </div>
                )}
              </div>
            )}

            <button
              type="submit"
              disabled={submitting}
              className="w-full py-3.5 px-5 rounded-xl bg-[#B84A27] hover:bg-[#943618] disabled:opacity-50 text-white text-xs font-bold inline-flex items-center justify-center gap-2 transition-colors cursor-pointer"
            >
              {submitting ? 'Procesando...' : mode === 'login' ? 'Iniciar sesión' : mode === 'register' ? 'Crear cuenta' : 'Confirmar operación'}
              <ArrowRight className="w-4 h-4" />
            </button>

            {(mode === 'login' || mode === 'register') && (
              <a
                href={authApi.getGoogleStartUrl(returnTo)}
                className="w-full py-3 px-4 rounded-xl border border-[#D8CCBA] bg-[#FAF7F2] hover:border-[#12232E] text-xs font-bold text-[#12232E] flex items-center justify-center gap-2.5 transition-colors"
              >
                <GoogleMark className="w-4 h-4" />
                Continuar con Google
              </a>
            )}
          </form>

          {/* Acceso Rápido Vista Previa: solo visible en desarrollo o si se habilita explícitamente */}
          {(import.meta.env.DEV || import.meta.env.VITE_ENABLE_DEMO_LOGIN === 'true') && (
            <div className="rounded-2xl border border-[#E5DDD0] bg-[#F3EDE2]/80 p-5 space-y-3">
              <div className="flex items-center gap-2 text-xs font-bold text-[#12232E]">
                <Sparkles className="w-4 h-4 text-[#B84A27]" />
                Acceso Rápido de Exploración {apiOnline === false ? '(API local apagada)' : '(Vista Previa)'}
              </div>
              <p className="text-[11px] text-[#5C6B73] leading-relaxed">
                Explora de inmediato el flujo completo del Portal del Viajero o la Consola Ejecutiva
                Administrativa:
              </p>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                <button
                  type="button"
                  onClick={() => void handleDemoQuickAccess('client')}
                  className="py-2.5 px-3.5 rounded-xl bg-[#FFFCF8] border border-[#D2C6B4] hover:border-[#B84A27] text-xs font-bold text-[#12232E] inline-flex items-center justify-center gap-1.5 cursor-pointer"
                >
                  <UserRound className="w-3.5 h-3.5 text-[#B84A27]" />
                  Entrar como Viajero
                </button>
                <button
                  type="button"
                  onClick={() => void handleDemoQuickAccess('admin')}
                  className="py-2.5 px-3.5 rounded-xl bg-[#12232E] hover:bg-[#263D4D] text-xs font-bold text-white inline-flex items-center justify-center gap-1.5 cursor-pointer"
                >
                  <LayoutDashboard className="w-3.5 h-3.5 text-[#C89B54]" />
                  Entrar como Admin
                </button>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
