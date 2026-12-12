# Multi-stage Dockerfile for Escape Together – Internet Edition (Render / Railway / Fly.io)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/EscapeTogether.Shared/EscapeTogether.Shared.csproj src/EscapeTogether.Shared/
COPY src/EscapeTogether.Server/EscapeTogether.Server.csproj src/EscapeTogether.Server/
COPY src/EscapeTogether.InternetServer/EscapeTogether.InternetServer.csproj src/EscapeTogether.InternetServer/
RUN dotnet restore src/EscapeTogether.InternetServer/EscapeTogether.InternetServer.csproj

COPY src/EscapeTogether.Shared/ src/EscapeTogether.Shared/
COPY src/EscapeTogether.Server/ src/EscapeTogether.Server/
COPY src/EscapeTogether.InternetServer/ src/EscapeTogether.InternetServer/

RUN dotnet publish src/EscapeTogether.InternetServer/EscapeTogether.InternetServer.csproj \
    -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Persistent data directory for SQLite (mount a volume at /data in Fly.io / Railway / Render)
RUN mkdir -p /data
ENV PORT=8080
ENV DATABASE_PATH=/data/escapetogether-internet.db
ENV DISCONNECT_GRACE_SECONDS=45
ENV SEED_DEMO_ACCOUNTS=false

COPY --from=build /app/publish .
EXPOSE 8080

ENTRYPOINT ["dotnet", "EscapeTogether.InternetServer.dll"]
