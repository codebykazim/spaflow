# Build from the repository root: docker build -f backend/Dockerfile --target api .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY backend/ backend/
RUN dotnet restore backend/SpaFlow.Api/SpaFlow.Api.csproj --locked-mode \
 && dotnet restore backend/SpaFlow.Database/SpaFlow.Database.csproj --locked-mode
RUN dotnet publish backend/SpaFlow.Api/SpaFlow.Api.csproj -c Release --no-restore -o /out/api \
 && dotnet publish backend/SpaFlow.Database/SpaFlow.Database.csproj -c Release --no-restore -o /out/database

# Creates and updates the database, then exits.
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS migrate
WORKDIR /app
COPY --from=build /out/database .
USER $APP_UID
ENTRYPOINT ["dotnet", "SpaFlow.Database.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS api
WORKDIR /app
COPY --from=build /out/api .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "SpaFlow.Api.dll"]
