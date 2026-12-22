#See https://aka.ms/containerfastmode to understand how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base

WORKDIR /app
RUN apt-get update && apt-get install -y curl && apt-get clean && rm -rf /var/lib/apt/lists/*
ENV TZ="Europe/Copenhagen"
EXPOSE 8080
EXPOSE 8081

RUN useradd -m -u 1003 appuser

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ["DMIProxy/DMIProxy.csproj", "DMIProxy/"]
RUN dotnet restore "DMIProxy/DMIProxy.csproj"
COPY . .
WORKDIR "/src/DMIProxy"
RUN dotnet build "DMIProxy.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "DMIProxy.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

USER appuser

HEALTHCHECK --start-period=300s --interval=30s --timeout=10s --retries=3 CMD curl --fail http://localhost:8080/healthcheck || exit 1

ENTRYPOINT ["dotnet", "DMIProxy.dll"]