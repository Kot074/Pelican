FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Pelican.Proxy/Pelican.Proxy.csproj", "Pelican.Proxy/"]
RUN dotnet restore "Pelican.Proxy/Pelican.Proxy.csproj"

COPY . .
RUN dotnet publish "Pelican.Proxy/Pelican.Proxy.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 7401
ENV ASPNETCORE_URLS=http://+:7401
ENV ASPNETCORE_ENVIRONMENT=Production
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 CMD curl -f http://localhost:7401/api/info || exit 1
COPY --from=build /app/publish .
ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright
ARG TARGETARCH
RUN case "$TARGETARCH" in amd64) node_arch=x64 ;; arm64) node_arch=arm64 ;; *) exit 1 ;; esac \
    && ./.playwright/node/linux-$node_arch/node ./.playwright/package/cli.js install --with-deps --only-shell chromium \
    && rm -rf /var/lib/apt/lists/*
ENTRYPOINT ["dotnet", "Pelican.Proxy.dll"]
