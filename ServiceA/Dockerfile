FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ServiceA/ ServiceA/
COPY ServiceB/Protos/ ServiceB/Protos/

RUN dotnet restore ServiceA/ServiceA.csproj
RUN dotnet publish ServiceA/ServiceA.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app

COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080

EXPOSE 8080
ENTRYPOINT ["dotnet", "ServiceA.dll"]
