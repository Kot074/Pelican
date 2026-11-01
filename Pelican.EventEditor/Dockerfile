FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Pelican.EventEditor.csproj", "./"]
RUN dotnet restore "Pelican.EventEditor.csproj"
COPY . .
RUN dotnet publish "Pelican.EventEditor.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
EXPOSE 7406
ENV ASPNETCORE_URLS=http://+:7406
ENV ASPNETCORE_ENVIRONMENT=Production
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
HEALTHCHECK --interval=30s --timeout=3s --start-period=10s --retries=3 CMD curl -f http://localhost:7406/api/info || exit 1
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "Pelican.EventEditor.dll"]