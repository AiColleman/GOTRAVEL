import { fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it } from 'vitest';
import { AuthProvider } from '../context/AuthContext';
import { FavoritesProvider } from '../context/FavoritesContext';
import { ToastProvider } from '../context/ToastContext';
import {
  ExperienceCard,
  HotelEditorialCard,
  ReservationTravelVoucher,
} from '../components/ui/EditorialPrimitives';
import { encodeIsoQrCode } from '../lib/qrCode';
import { SHOWCASE_HOTELS, SHOWCASE_TOURS } from '../lib/peruCatalog';
import { AdminInfrastructurePage } from '../pages/admin/AdminInfrastructurePage';

function renderWithProviders(ui: React.ReactElement) {
  return render(
    <ToastProvider>
      <AuthProvider>
        <FavoritesProvider>
          <MemoryRouter>{ui}</MemoryRouter>
        </FavoritesProvider>
      </AuthProvider>
    </ToastProvider>
  );
}

describe('Spec 016 — Observabilidad Redis/RabbitMQ, Trending ZSET y Voucher QR Firmado', () => {
  it('codifica un token firmado HMAC-SHA256 DMGO-V1 (87 bytes) en una matriz QR ISO/IEC 18004 Versión 5 válida', () => {
    const signedToken =
      'DMGO-V1.R-00981234.a1b2c3d4e5f64789a1b2c3d4e5f64789.1765580000.9F4C2A1B8E7D6C5A4B3F2E1D';
    expect(signedToken).toHaveLength(87);
    const qr = encodeIsoQrCode(signedToken);
    expect(qr.version).toBe(5);
    expect(qr.size).toBe(37);
  });

  it('muestra la insignia En Tendencia en tarjetas de tours y hoteles con ranking activo', () => {
    renderWithProviders(
      <div>
        <ExperienceCard offer={SHOWCASE_TOURS[0]!} trendingRank={1} />
        <HotelEditorialCard hotel={SHOWCASE_HOTELS[0]!} trendingRank={2} />
      </div>
    );

    expect(screen.getByText('Top #1 Tendencia')).toBeInTheDocument();
    expect(screen.getByText('Top #2 Tendencia')).toBeInTheDocument();
  });

  it('renderiza la consola administrativa de Infraestructura, purga O(1) de caché, tabla DLQ y verificador QR', async () => {
    renderWithProviders(<AdminInfrastructurePage />);

    expect(
      await screen.findByRole('heading', {
        level: 1,
        name: /Infraestructura, Caché Redis & Colas RabbitMQ/i,
      })
    ).toBeInTheDocument();

    expect(screen.getByText(/PostgreSQL 16 \(SoT\)/i)).toBeInTheDocument();
    expect(screen.getByText(/Redis 7 \(Caché & ZSET\)/i)).toBeInTheDocument();
    expect(screen.getByText(/RabbitMQ 4 \(AMQP 0-9-1\)/i)).toBeInTheDocument();
    expect(screen.getByText(/Generación Asíncrona de Voucher Oficial QR/i)).toBeInTheDocument();
    expect(screen.getByText(/Recordatorio Pre-Expiración \(Cola Diferida 10m\)/i)).toBeInTheDocument();

    // Purga de caché en modo vista previa incrementa el epoch catalog de e2 a e3
    expect(screen.getByText('e2')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: /Purgar Catálogo/i }));
    expect(await screen.findByText('e3')).toBeInTheDocument();

    // Verificador QR HMAC-SHA256
    const qrInput = screen.getByLabelText(/Código QR firmado del voucher/i);
    fireEvent.change(qrInput, {
      target: {
        value:
          'DMGO-V1.R-12345678.a1b2c3d4e5f64789a1b2c3d4e5f64789.1765580000.9F4C2A1B8E7D6C5A4B3F2E1D',
      },
    });
    fireEvent.click(screen.getByRole('button', { name: /Validar Autenticidad QR/i }));
    expect(
      await screen.findByText(/Firma HMAC-SHA256 Auténtica · Embarque Autorizado/i)
    ).toBeInTheDocument();
  });

  it('renderiza el Pase Oficial de Viaje con botón de descarga PDF y código QR escaneable', () => {
    renderWithProviders(
      <ReservationTravelVoucher
        reservation={{
          id: 'demo-res-016',
          reservationNumber: 'R-20260016',
          status: 'confirmed',
          travelers: 2,
          total: '640.00',
          currency: 'PEN',
          paymentDeadlineAt: '2026-12-20T18:15:00Z',
          validationDeadlineAt: '2026-12-20T18:20:00Z',
          version: 2,
          offerNameHint: 'Aguas Turquesas de Millpu Full Day',
        }}
        travelerName="Camila Mendoza"
        travelerEmail="camila@dmgotravel.pe"
      />
    );

    expect(screen.getByText(/Orden #R-20260016/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /Descargar PDF Oficial/i })).toBeInTheDocument();
    expect(
      screen.getByRole('img', { name: /Código QR escaneable de la orden R-20260016/i })
    ).toBeInTheDocument();
  });
});
