# Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0@sha256:747cbade5bfd918a175ac32f8f1d931edec2c7d0d5397a3de72eaef1ac1f66d2 AS build
WORKDIR /src
COPY Klacks.Stt/Klacks.Stt.csproj Klacks.Stt/packages.lock.json Klacks.Stt/
RUN dotnet restore Klacks.Stt/Klacks.Stt.csproj --locked-mode
COPY NOTICE LICENSE THIRD-PARTY-LICENSES ./
COPY Klacks.Stt/ Klacks.Stt/
RUN dotnet publish Klacks.Stt/Klacks.Stt.csproj -c Release -o /app/publish --no-restore
RUN find /app/publish/runtimes -mindepth 1 -maxdepth 1 ! -name linux-x64 ! -name linux-arm64 -exec rm -rf {} +

FROM mcr.microsoft.com/dotnet/aspnet:10.0@sha256:8af87eba5e7cdafb1514d7388be287365da97c132509e84dfe252ffd552398ca AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8000 \
    Stt__ModelDirectory=/models
RUN mkdir -p /models && chown app /models
VOLUME /models
COPY --from=build /app/publish .
COPY NOTICE LICENSE THIRD-PARTY-LICENSES /app/
USER app
EXPOSE 8000
ENTRYPOINT ["dotnet", "Klacks.Stt.dll"]
