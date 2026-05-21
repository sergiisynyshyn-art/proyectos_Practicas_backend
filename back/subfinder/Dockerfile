FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
EXPOSE 5300

# Instalar dependencias necesarias para subfinder
RUN apt-get update && apt-get install -y \
    curl \
    git \
    wget \
    && rm -rf /var/lib/apt/lists/*

# Instalar Go (necesario para compilar subfinder)
RUN apt-get update && apt-get install -y \
    golang-go \
    && rm -rf /var/lib/apt/lists/*

# Instalar subfinder
RUN go install -v github.com/projectdiscovery/subfinder/v2/cmd/subfinder@latest && \
    cp /root/go/bin/subfinder /usr/local/bin/

ENV ASPNETCORE_URLS=http://+:5300
ENV ASPNETCORE_ENVIRONMENT=Production

ENTRYPOINT ["dotnet", "subfinder.dll"]

