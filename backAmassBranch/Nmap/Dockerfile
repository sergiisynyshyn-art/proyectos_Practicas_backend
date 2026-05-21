FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
EXPOSE 5165

# Instalar nmap y curl
RUN apt-get update && apt-get install -y nmap curl && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_URLS=http://+:5165
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "Nmap.dll"]
