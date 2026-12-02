# Build-Kontext ist der Lösungsordner:  docker build -f ClaudePet.Server/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ClaudePet.Shared/ ClaudePet.Shared/
COPY ClaudePet.Server/ ClaudePet.Server/
RUN dotnet publish ClaudePet.Server/ClaudePet.Server.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /app .
ENV PORT=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ClaudePet.Server.dll"]
