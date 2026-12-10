# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Restore first so the package layer is cached until the project file changes
COPY WMS.SLAP.Algorithm.csproj ./
RUN dotnet restore WMS.SLAP.Algorithm.csproj

COPY . .
RUN dotnet publish WMS.SLAP.Algorithm.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080

# Render provides the port to listen on through PORT; 8080 is used when running elsewhere
CMD ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet WMS.SLAP.Algorithm.dll"]
