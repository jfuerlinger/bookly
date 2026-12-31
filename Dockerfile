# syntax=docker/dockerfile:1
# Two images from one file: --target api and --target ui

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0-alpine AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/ src/
COPY docs/benutzerhandbuch/ docs/benutzerhandbuch/
# Commit, which the help page shows
ARG REVISION=
RUN dotnet publish src/Bookly.Api -c Release -o /publish/api -p:UseAppHost=false \
 && dotnet publish src/Bookly.Ui -c Release -o /publish/ui -p:UseAppHost=false -p:SourceRevisionId=$REVISION

# "extra" brings ICU (German formats and sorting) and time zones
FROM mcr.microsoft.com/dotnet/aspnet:11.0-alpine-extra AS base
WORKDIR /app
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=40s CMD wget -q -O /dev/null http://127.0.0.1:8080/health || exit 1

FROM base AS api
COPY --from=build /publish/api .
USER $APP_UID
ENTRYPOINT ["dotnet", "Bookly.Api.dll"]

FROM base AS ui
COPY --from=build /publish/ui .
# Keys for login cookies and forms; mount a volume here so that they survive an update
RUN mkdir /keys && chown $APP_UID:$APP_UID /keys && chmod 700 /keys
ENV DataProtection__KeyPath=/keys
VOLUME /keys
USER $APP_UID
ENTRYPOINT ["dotnet", "Bookly.Ui.dll"]
