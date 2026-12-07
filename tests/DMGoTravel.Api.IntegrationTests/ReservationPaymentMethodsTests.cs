using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace DMGoTravel.Api.IntegrationTests;

/// <summary>
/// Pruebas de integración separadas para el flujo completo de reserva y pago
/// con Tarjeta (card) y Yape (yape) contra PostgreSQL 16 real.
/// </summary>
[Collection("Integration")]
public sealed class ReservationPaymentMethodsTests : ApiTestBase
{
    public ReservationPaymentMethodsTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact(DisplayName = "Reserva con pago mediante Tarjeta (card) confirma la reserva y persiste el cobro")]
    public async Task ReservationPayment_WithCard_ShouldApproveAndConfirmReservation()
    {
        var user = await RegisterVerifiedUserAsync();
        var (_, departureId) = await GetTourAsync();

        var createResponse = await CreateReservationAsync(user.AccessToken, departureId, travelers: 2);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdReservation = await ReadJsonAsync(createResponse);
        var reservationId = createdReservation.GetProperty("id").GetGuid();
        var expectedTotal = createdReservation.GetProperty("total").GetString();
        createdReservation.GetProperty("status").GetString().Should().Be("pending");

        var idempotencyKey = $"pay-card-{Guid.NewGuid():N}";
        var payResponse = await StartPaymentWithTokenAsync(
            user.AccessToken,
            reservationId,
            method: "card",
            tokenId: "tkn_test_card_integration_001",
            email: user.Email,
            idempotencyKey: idempotencyKey);

        payResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var payJson = await ReadJsonAsync(payResponse);
        var payment = payJson.GetProperty("payment");
        var paymentId = payment.GetProperty("id").GetGuid();

        payment.GetProperty("reservationId").GetGuid().Should().Be(reservationId);
        payment.GetProperty("method").GetString().Should().Be("card");
        payment.GetProperty("status").GetString().Should().Be("approved");
        payment.GetProperty("currency").GetString().Should().Be("PEN");
        payment.GetProperty("amount").GetString().Should().Be(expectedTotal);
        payJson.GetProperty("providerData").GetProperty("providerReference").GetString().Should().NotBeNullOrWhiteSpace();

        // Consulta del intento de pago persistido
        var getPaymentResponse = await SendWithBearerAsync(
            HttpMethod.Get,
            $"/api/v1/payments/{paymentId}",
            user.AccessToken);
        getPaymentResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var persistedPayment = await ReadJsonAsync(getPaymentResponse);
        persistedPayment.GetProperty("method").GetString().Should().Be("card");
        persistedPayment.GetProperty("status").GetString().Should().Be("approved");

        // La reserva debe quedar confirmada
        var getReservationResponse = await SendWithBearerAsync(
            HttpMethod.Get,
            $"/api/v1/reservations/{reservationId}",
            user.AccessToken);
        getReservationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmedReservation = await ReadJsonAsync(getReservationResponse);
        confirmedReservation.GetProperty("status").GetString().Should().Be("confirmed");

        // Reintento idempotente con la misma clave devuelve el mismo pago sin duplicar
        var replayResponse = await StartPaymentWithTokenAsync(
            user.AccessToken,
            reservationId,
            method: "card",
            tokenId: "tkn_test_card_integration_001",
            email: user.Email,
            idempotencyKey: idempotencyKey);
        replayResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var replayJson = await ReadJsonAsync(replayResponse);
        replayJson.GetProperty("payment").GetProperty("id").GetGuid().Should().Be(paymentId);
    }

    [Fact(DisplayName = "Reserva con pago mediante Yape (yape) confirma la reserva y persiste el cobro")]
    public async Task ReservationPayment_WithYape_ShouldApproveAndConfirmReservation()
    {
        var user = await RegisterVerifiedUserAsync();
        var (_, departureId) = await GetTourAsync();

        var createResponse = await CreateReservationAsync(user.AccessToken, departureId, travelers: 1);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var createdReservation = await ReadJsonAsync(createResponse);
        var reservationId = createdReservation.GetProperty("id").GetGuid();
        var expectedTotal = createdReservation.GetProperty("total").GetString();
        createdReservation.GetProperty("status").GetString().Should().Be("pending");

        var idempotencyKey = $"pay-yape-{Guid.NewGuid():N}";
        var payResponse = await StartPaymentWithTokenAsync(
            user.AccessToken,
            reservationId,
            method: "yape",
            tokenId: "tkn_test_yape_integration_001",
            email: user.Email,
            idempotencyKey: idempotencyKey);

        payResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var payJson = await ReadJsonAsync(payResponse);
        var payment = payJson.GetProperty("payment");
        var paymentId = payment.GetProperty("id").GetGuid();

        payment.GetProperty("reservationId").GetGuid().Should().Be(reservationId);
        payment.GetProperty("method").GetString().Should().Be("yape");
        payment.GetProperty("status").GetString().Should().Be("approved");
        payment.GetProperty("currency").GetString().Should().Be("PEN");
        payment.GetProperty("amount").GetString().Should().Be(expectedTotal);
        payJson.GetProperty("providerData").GetProperty("providerReference").GetString().Should().NotBeNullOrWhiteSpace();

        // Consulta del intento de pago persistido
        var getPaymentResponse = await SendWithBearerAsync(
            HttpMethod.Get,
            $"/api/v1/payments/{paymentId}",
            user.AccessToken);
        getPaymentResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var persistedPayment = await ReadJsonAsync(getPaymentResponse);
        persistedPayment.GetProperty("method").GetString().Should().Be("yape");
        persistedPayment.GetProperty("status").GetString().Should().Be("approved");

        // La reserva debe quedar confirmada
        var getReservationResponse = await SendWithBearerAsync(
            HttpMethod.Get,
            $"/api/v1/reservations/{reservationId}",
            user.AccessToken);
        getReservationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var confirmedReservation = await ReadJsonAsync(getReservationResponse);
        confirmedReservation.GetProperty("status").GetString().Should().Be("confirmed");

        // Reintento idempotente con la misma clave devuelve el mismo pago sin duplicar
        var replayResponse = await StartPaymentWithTokenAsync(
            user.AccessToken,
            reservationId,
            method: "yape",
            tokenId: "tkn_test_yape_integration_001",
            email: user.Email,
            idempotencyKey: idempotencyKey);
        replayResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var replayJson = await ReadJsonAsync(replayResponse);
        replayJson.GetProperty("payment").GetProperty("id").GetGuid().Should().Be(paymentId);
    }

    private async Task<HttpResponseMessage> StartPaymentWithTokenAsync(
        string accessToken,
        Guid reservationId,
        string method,
        string tokenId,
        string email,
        string idempotencyKey)
    {
        var request = CreateBearerRequest(
            HttpMethod.Post,
            $"/api/v1/reservations/{reservationId}/payments",
            accessToken);
        request.Headers.Add("Idempotency-Key", idempotencyKey);
        request.Content = JsonContent.Create(new { method, tokenId, email }, options: JsonOptions);
        return await Client.SendAsync(request, Ct);
    }
}
