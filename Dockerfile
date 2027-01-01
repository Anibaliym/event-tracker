# Compilar con el SDK y reutilizar la restauración si solo cambia el código.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src/EventTracking.Api
COPY EventTracking.Api/EventTracking.Api.csproj ./
RUN dotnet restore EventTracking.Api.csproj

COPY EventTracking.Api/ ./
RUN dotnet publish EventTracking.Api.csproj -c Release --no-restore \
    -o /app/publish -p:UseAppHost=false

# Ejecutar la API publicada sin el SDK y sin privilegios de administrador.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish/ ./

# Puerto local por defecto. Program.cs usa PORT cuando Render lo proporciona.
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "EventTracking.Api.dll"]
