FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
EXPOSE 5120

ENV ASPNETCORE_URLS=http://+:5120
ENV ASPNETCORE_ENVIRONMENT=Production
ENV OpenVas__Url=http://openvas-scanner:9392

ENTRYPOINT ["dotnet", "OpenVas.dll"]
