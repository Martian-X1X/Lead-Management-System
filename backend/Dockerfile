# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY LeadManagement.sln ./
COPY backend/src/LeadManagement.Domain/LeadManagement.Domain.csproj backend/src/LeadManagement.Domain/
COPY backend/src/LeadManagement.Application/LeadManagement.Application.csproj backend/src/LeadManagement.Application/
COPY backend/src/LeadManagement.Infrastructure/LeadManagement.Infrastructure.csproj backend/src/LeadManagement.Infrastructure/
COPY backend/src/LeadManagement.Api/LeadManagement.Api.csproj backend/src/LeadManagement.Api/
COPY backend/tests/LeadManagement.UnitTests/LeadManagement.UnitTests.csproj backend/tests/LeadManagement.UnitTests/

RUN dotnet restore LeadManagement.sln

COPY backend/ backend/
RUN dotnet publish backend/src/LeadManagement.Api/LeadManagement.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "LeadManagement.Api.dll"]
