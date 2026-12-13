using System.Globalization;
using System.Text;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Reservations;

namespace DMGoTravel.Application.Features.Reservations.Voucher;

/// <summary>
/// Generador PDF 1.4 autónomo del Pase Oficial de Viaje y Voucher Turístico DM GO TRAVEL (Spec 016).
/// Incrusta los snapshots congelados en hora oficial de Perú (UTC-5) y dibuja la matriz QR ISO/IEC 18004
/// firmada con HMAC-SHA256 usando primitivas vectoriales PDF (re f), sin dependencias externas.
/// </summary>
public static class VoucherPdfBuilder
{
    public static byte[] Build(
        Reservation reservation,
        string travelerFullName,
        string travelerEmail,
        VoucherSignatureToken token)
    {
        var snap = reservation.OfferSnapshot;
        var lodging = reservation.LodgingSnapshot;

        var offerName = snap?.OfferName ?? "Experiencia Turistica Oficial DM GO TRAVEL";
        var offerType = snap?.OfferType?.ToUpperInvariant() ?? "TOUR";
        var travelers = snap?.Travelers ?? 1;
        var startLima = snap is not null
            ? FormatLima(snap.DepartureStartsAtUtc)
            : "Confirmada segun itinerario";
        var endLima = snap is not null
            ? FormatLima(snap.DepartureEndsAtUtc)
            : "Segun itinerario";
        var issuedLima = FormatLima(token.IssuedAtUtc);

        var lines = new List<string>
        {
            "==========================================================================",
            "  DM GO TRAVEL - VIAJES PERU PREMIUM | PASE OFICIAL DE VIAJE Y VOUCHER    ",
            "==========================================================================",
            $"Orden Oficial       : #{reservation.ReservationNumber}",
            $"Estado Verificado   : {reservation.Status.ToString().ToUpperInvariant()}",
            $"Titular Registrado  : {Truncate(travelerFullName, 48)}",
            $"Correo Titular      : {Truncate(travelerEmail, 48)}",
            $"Sello Criptografico : {token.SignatureThumbprint} (HMAC-SHA256)",
            $"Emitido (Hora Peru) : {issuedLima} (UTC-5)",
            "--------------------------------------------------------------------------",
            "1. EXPERIENCIA TURISTICA CONGELADA (SNAPSHOT TRANSACCIONAL)",
            $"   Modalidad        : {offerType}",
            $"   Experiencia      : {Truncate(offerName, 52)}",
            $"   Salida (Peru)    : {startLima}",
            $"   Retorno (Peru)   : {endLima}",
            $"   Pasajeros        : {travelers} {(travelers == 1 ? "viajero confirmado" : "viajeros confirmados")}",
            $"   Subtotal Tour    : S/ {reservation.TouristSubtotal.Amount.ToString("0.00", CultureInfo.InvariantCulture)} {reservation.TouristSubtotal.Currency}",
            "--------------------------------------------------------------------------",
            "2. ALOJAMIENTO ALIADO (24H)"
        };

        if (lodging is not null)
        {
            lines.Add($"   Propiedad Aliada : {Truncate(lodging.HotelName, 52)}");
            lines.Add($"   Habitacion       : {Truncate(lodging.RoomTypeName, 40)} (Cap. {lodging.Capacity})");
            lines.Add($"   Check-In / Out   : {lodging.CheckInDate:yyyy-MM-dd} -> {lodging.CheckOutDate:yyyy-MM-dd} ({lodging.Nights} noche(s))");
            lines.Add($"   Subtotal Hotel   : S/ {reservation.LodgingSubtotal.Amount.ToString("0.00", CultureInfo.InvariantCulture)} {reservation.LodgingSubtotal.Currency}");
        }
        else
        {
            lines.Add("   Modalidad        : Solo experiencia turistica (sin alojamiento adicional)");
        }

        lines.Add("--------------------------------------------------------------------------");
        lines.Add("3. LIQUIDACION TOTAL Y VERIFICACION DE EMBARQUE QR");
        lines.Add($"   TOTAL VALIDADO   : S/ {reservation.Total.Amount.ToString("0.00", CultureInfo.InvariantCulture)} {reservation.Total.Currency}");
        lines.Add($"   Codigo QR        : {token.VerificationCode[..Math.Min(44, token.VerificationCode.Length)]}...");
        lines.Add("   Presente este voucher digital o impreso 15 min antes del embarque.");
        lines.Add("   El guia valida la firma HMAC-SHA256 escaneando el codigo QR inferior.");
        lines.Add("==========================================================================");

        var qrModules = QrCodeMatrixEncoder.Encode(token.QrPayload);
        return AssembleSinglePageVoucherPdf(lines, qrModules, reservation.ReservationNumber, token.SignatureThumbprint);
    }

    private static byte[] AssembleSinglePageVoucherPdf(
        IReadOnlyList<string> lines,
        bool[][] qrModules,
        string reservationNumber,
        string thumbprint)
    {
        var stream = new StringBuilder(8192);

        // Banda superior editorial oscura (#12232E -> RGB 0.07 0.14 0.18)
        stream.Append("0.07 0.14 0.18 rg\n36 738 540 28 re f\n");
        stream.Append("BT\n0.98 0.97 0.95 rg\n/F2 11 Tf\n48 748 Td\n");
        stream.Append($"(DM GO TRAVEL - VOUCHER TURISTICO OFICIAL #{EscapePdfAscii(reservationNumber)}) Tj\nET\n");

        // Cuerpo tabular en Courier
        stream.Append("0.07 0.14 0.18 rg\nBT\n/F1 8.6 Tf\n36 716 Td\n13.5 TL\n");
        for (var i = 0; i < lines.Count; i++)
        {
            var safe = EscapePdfAscii(lines[i]);
            if (i == 0)
            {
                stream.Append($"({safe}) Tj\n");
            }
            else
            {
                stream.Append($"T* ({safe}) Tj\n");
            }
        }
        stream.Append("ET\n");

        // Recuadro inferior de validación con QR vectorial ISO/IEC 18004
        stream.Append("0.82 0.77 0.68 RG\n1 w\n36 92 540 156 re S\n");

        var qrSize = qrModules.Length;
        const double boxSizePt = 118.0;
        var cellPt = Math.Round(boxSizePt / (qrSize + 4), 3);
        var qrOriginX = 432.0;
        var qrTopY = 234.0;

        // Fondo blanco de zona silenciosa QR
        stream.Append("1 1 1 rg\n");
        stream.AppendFormat(
            CultureInfo.InvariantCulture,
            "{0:0.##} {1:0.##} {2:0.##} {2:0.##} re f\n",
            qrOriginX - (2 * cellPt),
            qrTopY - ((qrSize + 2) * cellPt),
            (qrSize + 4) * cellPt);

        // Módulos oscuros QR
        stream.Append("0.07 0.14 0.18 rg\n");
        for (var r = 0; r < qrSize; r++)
        {
            var y = qrTopY - ((r + 1) * cellPt);
            for (var c = 0; c < qrSize; c++)
            {
                if (qrModules[r][c])
                {
                    var x = qrOriginX + (c * cellPt);
                    stream.AppendFormat(
                        CultureInfo.InvariantCulture,
                        "{0:0.###} {1:0.###} {2:0.###} {2:0.###} re f\n",
                        x,
                        y,
                        cellPt);
                }
            }
        }

        // Texto junto al QR
        stream.Append("BT\n/F2 10 Tf\n52 216 Td\n15 TL\n");
        stream.Append("(CONTROL DE EMBARQUE CON FIRMA CRIPTOGRAFICA QR) Tj\n");
        stream.Append("/F1 8.5 Tf\n");
        stream.Append($"T* (Orden Oficial : #{EscapePdfAscii(reservationNumber)}) Tj\n");
        stream.Append($"T* (Huella HMAC   : {EscapePdfAscii(thumbprint)}) Tj\n");
        stream.Append("T* (Estandar QR   : ISO/IEC 18004 Vectorial Escaneable) Tj\n");
        stream.Append("T* (Verificacion  : GET /api/v1/vouchers/verify?code=<QR>) Tj\n");
        stream.Append("T* (Agencia       : DM GO TRAVEL - Ayacucho & Peru Premium) Tj\n");
        stream.Append("ET\n");

        var streamContent = stream.ToString();
        var streamLength = Encoding.ASCII.GetByteCount(streamContent);

        var objects = new List<string>
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [5 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n",
            "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Courier-Bold >>\nendobj\n",
            "5 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents 6 0 R >>\nendobj\n",
            $"6 0 obj\n<< /Length {streamLength} >>\nstream\n{streamContent}endstream\nendobj\n"
        };

        using var ms = new MemoryStream();
        void WriteAscii(string text)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            ms.Write(bytes, 0, bytes.Length);
        }

        WriteAscii("%PDF-1.4\n");
        var offsets = new List<long> { 0 };
        foreach (var obj in objects)
        {
            offsets.Add(ms.Position);
            WriteAscii(obj);
        }

        var xrefPosition = ms.Position;
        WriteAscii($"xref\n0 {offsets.Count}\n");
        WriteAscii("0000000000 65535 f \n");
        for (var i = 1; i < offsets.Count; i++)
        {
            WriteAscii($"{offsets[i]:D10} 00000 n \n");
        }

        WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPosition}\n%%EOF\n");
        return ms.ToArray();
    }

    private static string FormatLima(DateTime utc) =>
        utc.AddHours(-5).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string Truncate(string? value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "-";
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLen ? trimmed : trimmed[..(maxLen - 3)] + "...";
    }

    private static string EscapePdfAscii(string input)
    {
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            var normalized = ch switch
            {
                'á' => 'a', 'é' => 'e', 'í' => 'i', 'ó' => 'o', 'ú' => 'u', 'ñ' => 'n',
                'Á' => 'A', 'É' => 'E', 'Í' => 'I', 'Ó' => 'O', 'Ú' => 'U', 'Ñ' => 'N',
                _ => ch is >= ' ' and <= '~' ? ch : '-'
            };

            if (normalized is '(' or ')' or '\\')
            {
                sb.Append('\\');
            }

            sb.Append(normalized);
        }

        return sb.ToString();
    }
}
