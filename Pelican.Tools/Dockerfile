FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Pelican.Tools.sln", ""]
COPY ["Pelican.Tools/Pelican.Tools.csproj", "Pelican.Tools/"]

RUN dotnet restore "Pelican.Tools/Pelican.Tools.csproj"

COPY . .
WORKDIR "Pelican.Tools"
RUN dotnet build "Pelican.Tools.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Pelican.Tools.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

EXPOSE 7405

ENV ASPNETCORE_URLS=http://+:7405
ENV ASPNETCORE_ENVIRONMENT=Production

RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 \
  CMD curl -f http://localhost:7405/api/info || exit 1

COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "Pelican.Tools.dll"]
