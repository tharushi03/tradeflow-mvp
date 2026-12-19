# TradeFlow API (ASP.NET Core). Build context: server/  (see docker-compose.yml)

# ---- build: restore and publish with the full SDK ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so the package restore is cached until a .csproj changes.
COPY global.json Directory.Build.props ./
COPY src/TradeFlow.Core/TradeFlow.Core.csproj src/TradeFlow.Core/
COPY src/TradeFlow.Data/TradeFlow.Data.csproj src/TradeFlow.Data/
COPY src/TradeFlow.Api/TradeFlow.Api.csproj src/TradeFlow.Api/
RUN dotnet restore src/TradeFlow.Api/TradeFlow.Api.csproj

COPY src/ src/
RUN dotnet publish src/TradeFlow.Api/TradeFlow.Api.csproj -c Release -o /app --no-restore

# ---- run: small runtime-only image ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# curl, for the container health check
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app .

# Same port as before, so the website and tests need no changes. Runs as a non-root user.
ENV ASPNETCORE_HTTP_PORTS=8000
EXPOSE 8000
USER $APP_UID

ENTRYPOINT ["dotnet", "TradeFlow.Api.dll"]
