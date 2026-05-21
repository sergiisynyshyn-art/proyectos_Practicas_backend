FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 5223
EXPOSE 7010

# Instalar httpx
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
RUN bash <(curl -s https://raw.githubusercontent.com/projectdiscovery/httpx/main/install.sh)

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["HttpXApi/HttpXApi.csproj", "HttpXApi/"]
RUN dotnet restore "HttpXApi/HttpXApi.csproj"

COPY . .
WORKDIR "/src/HttpXApi"
RUN dotnet build "./HttpXApi.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./HttpXApi.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENV ASPNETCORE_URLS=http://+:5223
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "HttpXApi.dll"]
