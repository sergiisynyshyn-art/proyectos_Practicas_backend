﻿FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
EXPOSE 5223

# Instalar httpx (pero no fallar si hay error)
RUN curl -s https://raw.githubusercontent.com/projectdiscovery/httpx/main/install.sh | bash || true

ENV ASPNETCORE_URLS=http://+:5223
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "HttpXApi.dll"]
