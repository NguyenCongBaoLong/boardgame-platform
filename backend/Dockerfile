# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first for Docker layer caching
COPY src/BoardGame.Engine/BoardGame.Engine.csproj src/BoardGame.Engine/
COPY src/BoardGame.Api/BoardGame.Api.csproj src/BoardGame.Api/
RUN dotnet restore src/BoardGame.Api/BoardGame.Api.csproj

# Copy source and publish
COPY src/BoardGame.Engine/ src/BoardGame.Engine/
COPY src/BoardGame.Api/ src/BoardGame.Api/
RUN dotnet publish src/BoardGame.Api/BoardGame.Api.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=10000

COPY --from=build /app/publish ./

EXPOSE 10000
ENTRYPOINT ["dotnet", "BoardGame.Api.dll"]
