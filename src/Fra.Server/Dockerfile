FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/Fra.Server/Fra.Server.csproj src/Fra.Server/
RUN dotnet restore src/Fra.Server/Fra.Server.csproj
COPY . .
RUN dotnet publish src/Fra.Server/Fra.Server.csproj -c Release -o /app/publish --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Fra.Server.dll"]
