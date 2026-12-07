# =============================================================================
# Stage 1: Build & Publish (.NET 10 SDK)
# =============================================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copiar únicamente archivos de proyecto primero para aprovechar la caché de capas Docker
COPY global.json ./
COPY src/DMGoTravel.Domain/DMGoTravel.Domain.csproj src/DMGoTravel.Domain/
COPY src/DMGoTravel.Application/DMGoTravel.Application.csproj src/DMGoTravel.Application/
COPY src/DMGoTravel.Infrastructure/DMGoTravel.Infrastructure.csproj src/DMGoTravel.Infrastructure/
COPY src/DMGoTravel.Api/DMGoTravel.Api.csproj src/DMGoTravel.Api/

RUN dotnet restore src/DMGoTravel.Api/DMGoTravel.Api.csproj

# Copiar el código fuente de la solución y publicar en modo Release
COPY src/ src/

RUN dotnet publish src/DMGoTravel.Api/DMGoTravel.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

# =============================================================================
# Stage 2: Runtime mínimo (.NET 10 ASP.NET Core, usuario no-root)
# =============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Copiar binarios publicados y el contrato OpenAPI 3.1 servido por /openapi/v1.yaml
COPY --from=build /app/publish ./
COPY sdd/diseno/openapi/dmgo-api-v1.yaml ./sdd/diseno/openapi/dmgo-api-v1.yaml

# Preparar librerías nativas requeridas por Npgsql (GSSAPI) y directorios escribibles para el usuario no-root
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /app/App_Data/keys /app/App_Data/media \
    && chown -R app:app /app

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_EnableDiagnostics=0

EXPOSE 8080

USER app

ENTRYPOINT ["dotnet", "DMGoTravel.Api.dll"]
