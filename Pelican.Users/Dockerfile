FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Pelican.Users.sln .
COPY Pelican.Users/Pelican.Users.csproj Pelican.Users/
COPY Pelican.Users.Tests/Pelican.Users.Tests.csproj Pelican.Users.Tests/
RUN dotnet restore
COPY . .
RUN dotnet publish Pelican.Users/Pelican.Users.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update && apt-get install -y libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
EXPOSE 7400
ENTRYPOINT ["dotnet", "Pelican.Users.dll"]
