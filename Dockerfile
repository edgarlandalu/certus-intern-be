FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilacion
WORKDIR /fuente
COPY global.json ./
COPY src/Certus.Api/Certus.Api.csproj src/Certus.Api/
RUN dotnet restore src/Certus.Api
COPY src ./src
RUN dotnet publish src/Certus.Api --no-restore -c Release -o /publicado

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilacion /publicado ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Certus.Api.dll"]
