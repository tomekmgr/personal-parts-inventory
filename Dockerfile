FROM node:26-alpine AS frontend
WORKDIR /src
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src
COPY backend/global.json backend/Directory.Build.props backend/Directory.Packages.props ./
COPY backend/src/Ppi.Api/Ppi.Api.csproj src/Ppi.Api/
COPY backend/src/Ppi.Application/Ppi.Application.csproj src/Ppi.Application/
COPY backend/src/Ppi.Domain/Ppi.Domain.csproj src/Ppi.Domain/
COPY backend/src/Ppi.Infrastructure/Ppi.Infrastructure.csproj src/Ppi.Infrastructure/
RUN dotnet restore src/Ppi.Api
COPY backend/src/ src/
RUN dotnet publish src/Ppi.Api --no-restore -c Release -o /app -p:CSharpier_Bypass=true

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# Npgsql loads GSSAPI for Kerberos auth; without it, it logs an error at startup.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=backend /app ./
COPY --from=frontend /src/dist ./wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Ppi.Api.dll"]
