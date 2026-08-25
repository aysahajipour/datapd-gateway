# DataPdAI.Gateway — multi-stage production image (.NET 8)
# Build: docker build -t datapdai-gateway:local .
# Run:   supply ConnectionStrings__GatewayDatabase, Jwt__Key, etc. via env.
# Do NOT bake secrets into the image.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY DataPdAI.Gateway.csproj ./
RUN dotnet restore DataPdAI.Gateway.csproj

COPY . ./
RUN dotnet publish DataPdAI.Gateway.csproj \
    -c Release \
    -o /app/publish \
    --no-restore \
    /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:5064 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && groupadd --system --gid 1654 appgroup \
    && useradd --system --uid 1654 --gid appgroup --create-home appuser \
    && chown -R appuser:appgroup /app

COPY --from=build --chown=appuser:appgroup /app/publish ./

USER appuser

EXPOSE 5064

HEALTHCHECK --interval=15s --timeout=5s --start-period=40s --retries=3 \
  CMD curl -fsS http://127.0.0.1:5064/health/live || exit 1

ENTRYPOINT ["dotnet", "DataPdAI.Gateway.dll"]
