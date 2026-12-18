FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["global.json", "./"]
COPY ["backend/src/Poker.Api/Poker.Api.csproj", "backend/src/Poker.Api/"]
COPY ["backend/src/Poker.Application/Poker.Application.csproj", "backend/src/Poker.Application/"]
COPY ["backend/src/Poker.Domain/Poker.Domain.csproj", "backend/src/Poker.Domain/"]
COPY ["backend/src/Poker.Infrastructure/Poker.Infrastructure.csproj", "backend/src/Poker.Infrastructure/"]
RUN dotnet restore "backend/src/Poker.Api/Poker.Api.csproj"
COPY . .
RUN dotnet publish "backend/src/Poker.Api/Poker.Api.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
USER 10001
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "Poker.Api.dll"]
