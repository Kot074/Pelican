FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Pelican.VectorMySQLProxy.sln", ""]
COPY ["Pelican.VectorMySQLProxy/Pelican.VectorMySQLProxy.csproj", "Pelican.VectorMySQLProxy/"]

RUN dotnet restore "Pelican.VectorMySQLProxy/Pelican.VectorMySQLProxy.csproj"

COPY . .
WORKDIR "Pelican.VectorMySQLProxy"
RUN dotnet build "Pelican.VectorMySQLProxy.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Pelican.VectorMySQLProxy.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

EXPOSE 7401

ENV ASPNETCORE_URLS=http://+:7401
ENV ASPNETCORE_ENVIRONMENT=Production

RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD curl -f http://localhost:7401/api/info || exit 1

COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "Pelican.VectorMySQLProxy.dll"]
