# syntax=docker/dockerfile:1

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first (cached layer as long as project files do not change).
COPY global.json Directory.Build.props FinanceTracker.sln ./
COPY src/FinanceTracker.Domain/FinanceTracker.Domain.csproj src/FinanceTracker.Domain/
COPY src/FinanceTracker.Application/FinanceTracker.Application.csproj src/FinanceTracker.Application/
COPY src/FinanceTracker.Infrastructure/FinanceTracker.Infrastructure.csproj src/FinanceTracker.Infrastructure/
COPY src/FinanceTracker.Api/FinanceTracker.Api.csproj src/FinanceTracker.Api/
RUN dotnet restore src/FinanceTracker.Api/FinanceTracker.Api.csproj

COPY src/ src/
RUN dotnet publish src/FinanceTracker.Api/FinanceTracker.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish \
    /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_RUNNING_IN_CONTAINER=true
EXPOSE 8080
COPY --from=build /app/publish .
# Non-root user provided by the official .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "FinanceTracker.Api.dll"]
