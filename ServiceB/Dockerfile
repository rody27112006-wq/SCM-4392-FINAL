FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

COPY ServiceB/ ServiceB/

RUN dotnet restore ServiceB/ServiceB.csproj
RUN dotnet publish ServiceB/ServiceB.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app

COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:5240

EXPOSE 5240
ENTRYPOINT ["dotnet", "ServiceB.dll"]
