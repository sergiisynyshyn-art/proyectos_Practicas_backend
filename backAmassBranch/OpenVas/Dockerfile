﻿FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
EXPOSE 5120

ENV ASPNETCORE_URLS=http://+:5120
ENV ASPNETCORE_ENVIRONMENT=Production
ENV OpenVas__Url=https://openvas-scanner:9390
ENV OpenVas__IgnoreSslCertificate=true
ENV OpenVas__ConnectionRetryCount=120
ENV OpenVas__ConnectionRetryDelayMs=15000

ENTRYPOINT ["dotnet", "OpenVas.dll"]
