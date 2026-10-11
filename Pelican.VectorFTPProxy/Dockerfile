FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Pelican.VectorFTPProxy.sln", ""]
COPY ["Pelican.VectorFTPProxy/Pelican.VectorFTPProxy.csproj", "Pelican.VectorFTPProxy/"]

RUN dotnet restore "Pelican.VectorFTPProxy/Pelican.VectorFTPProxy.csproj"

COPY . .
WORKDIR "Pelican.VectorFTPProxy"
RUN dotnet build "Pelican.VectorFTPProxy.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Pelican.VectorFTPProxy.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

EXPOSE 7403

ENV ASPNETCORE_URLS=http://+:7403
ENV ASPNETCORE_ENVIRONMENT=Production

RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD curl -f http://localhost:7403/api/info || exit 1

COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "Pelican.VectorFTPProxy.dll"]
