FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 5120
EXPOSE 7100

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src

COPY ["OpenVas/OpenVas.csproj", "OpenVas/"]
RUN dotnet restore "OpenVas/OpenVas.csproj"

COPY . .
WORKDIR "/src/OpenVas"
RUN dotnet build "./OpenVas.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "./OpenVas.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

ENV ASPNETCORE_URLS=http://+:5120
ENV ASPNETCORE_ENVIRONMENT=Production
ENV OpenVas__Url=http://openvas:9392

ENTRYPOINT ["dotnet", "OpenVas.dll"]
