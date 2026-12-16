# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:aff8e56307cc2389d1b07d60a2d9512402361d445be6e24630e1edf89ae50bcd AS build
WORKDIR /src
COPY Klacks.Stt/Klacks.Stt.csproj Klacks.Stt/packages.lock.json Klacks.Stt/
RUN dotnet restore Klacks.Stt/Klacks.Stt.csproj --locked-mode
COPY NOTICE LICENSE THIRD-PARTY-LICENSES ./
COPY Klacks.Stt/ Klacks.Stt/
RUN dotnet publish Klacks.Stt/Klacks.Stt.csproj -c Release -o /app/publish --no-restore
RUN find /app/publish/runtimes -mindepth 1 -maxdepth 1 ! -name linux-x64 ! -name linux-arm64 -exec rm -rf {} +

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:e4f02c02f087efd118ac2d279306df7ef2c686945dd9e42e53a5666564830cd7 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8000 \
    MALLOC_ARENA_MAX=2 \
    Stt__ModelDirectory=/models
RUN mkdir -p /models && chown app /models
VOLUME /models
COPY --from=build /app/publish .
COPY NOTICE LICENSE THIRD-PARTY-LICENSES /app/
USER app
EXPOSE 8000
ENTRYPOINT ["dotnet", "Klacks.Stt.dll"]
