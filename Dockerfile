FROM node:22-alpine AS frontend
WORKDIR /frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY frontend/ ./
ARG VITE_APP_VERSION=3.0.1
ARG VITE_APP_ENVIRONMENT=Testes
ENV VITE_APP_VERSION=$VITE_APP_VERSION
ENV VITE_APP_ENVIRONMENT=$VITE_APP_ENVIRONMENT
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend
WORKDIR /source
COPY api/InovElas.Api.csproj ./
RUN dotnet restore
COPY api/ ./
RUN dotnet publish -c Release -o /publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
RUN useradd -u 10001 --create-home inovelas && mkdir -p /data/uploads && chown -R inovelas:inovelas /data
COPY --from=backend /publish ./
COPY --from=frontend /frontend/dist ./wwwroot
COPY deploy/railway-entrypoint.sh /usr/local/bin/railway-entrypoint
RUN chmod 755 /usr/local/bin/railway-entrypoint
ENV ASPNETCORE_URLS=http://[::]:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENV Storage__UploadsPath=/data/uploads
ENV Storage__PrivatePath=/data/private-payments
EXPOSE 8080
ENTRYPOINT ["railway-entrypoint"]
