FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["MovieAdvisor.RestApi/MovieAdvisor.RestApi.csproj", "MovieAdvisor.RestApi/"]
RUN dotnet restore "MovieAdvisor.RestApi/MovieAdvisor.RestApi.csproj"
COPY . .
WORKDIR "/src/MovieAdvisor.RestApi"
RUN dotnet build "./MovieAdvisor.RestApi.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./MovieAdvisor.RestApi.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app

# curl is only here so HEALTHCHECK can talk to the service; the aspnet image ships neither
# curl nor wget.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# The SQLite database and the scraped Cineplex subscription key live on a mounted volume, so
# state survives redeploys. The directory is pre-created and chowned: a named volume mounted
# here inherits this ownership on first creation, otherwise the non-root user cannot write.
ENV Database__FilePath=/data/movieadvisor.db \
    Cineplex__KeyCacheFilePath=/data/cineplex-key.json
RUN mkdir -p /data && chown $APP_UID:$APP_UID /data
VOLUME /data

COPY --from=publish /app/publish .

USER $APP_UID
HEALTHCHECK --interval=30s --timeout=5s --retries=3 --start-period=15s \
  CMD curl -fsS http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "MovieAdvisor.RestApi.dll"]
