FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Pelican.Events.sln", ""]
COPY ["Pelican.Events/Pelican.Events.csproj", "Pelican.Events/"]

RUN dotnet restore "Pelican.Events/Pelican.Events.csproj"

COPY . .
WORKDIR "Pelican.Events"
RUN dotnet build "Pelican.Events.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Pelican.Events.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

EXPOSE 7404

ENV ASPNETCORE_URLS=http://+:7404
ENV ASPNETCORE_ENVIRONMENT=Development

RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*

COPY --from=publish /app/publish .

ENTRYPOINT ["dotnet", "Pelican.Events.dll"]
