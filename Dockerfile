# Один образ для Vercel: Vite-сборка и ASP.NET API.
# Весь трафик сайта идёт в этот контейнер, браузер вызывает /api на том же origin.

FROM node:24-alpine AS web
WORKDIR /web
COPY frontend/react-app/package.json frontend/react-app/package-lock.json ./
RUN npm ci
COPY frontend/react-app/ ./
ENV VITE_API_URL=/api
RUN npm run build \
    && ! grep -R -E 'SuperSecretKey|Password=postgres|127\.0\.0\.1:3001|ConnectionStrings' dist

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY backend/FormBuilderWithAnalytics.csproj ./
RUN dotnet restore FormBuilderWithAnalytics.csproj
COPY backend/ ./
RUN dotnet publish FormBuilderWithAnalytics.csproj -c Release -o /app/publish /p:UseAppHost=false \
    && rm -f /app/publish/appsettings.Development.json \
    && ! grep -E 'SuperSecretKey|Password=postgres' /app/publish/appsettings.json

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish ./
COPY --from=web /web/dist ./wwwroot
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    PORT=8080 \
    DOTNET_EnableDiagnostics=0
EXPOSE 8080
ENTRYPOINT ["dotnet", "FormBuilderWithAnalytics.dll"]
