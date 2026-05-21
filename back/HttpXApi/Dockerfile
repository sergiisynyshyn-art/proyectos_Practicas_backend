FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
EXPOSE 5223

# Instalar httpx
RUN apt-get update && apt-get install -y curl && rm -rf /var/lib/apt/lists/*
RUN curl -s https://raw.githubusercontent.com/projectdiscovery/httpx/main/install.sh | bash

ENV ASPNETCORE_URLS=http://+:5223
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "HttpXApi.dll"]
