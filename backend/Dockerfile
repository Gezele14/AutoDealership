FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.props ./
COPY src/AutoDealership.Domain/AutoDealership.Domain.csproj src/AutoDealership.Domain/
COPY src/AutoDealership.Application/AutoDealership.Application.csproj src/AutoDealership.Application/
COPY src/AutoDealership.Infrastructure/AutoDealership.Infrastructure.csproj src/AutoDealership.Infrastructure/
COPY src/AutoDealership.Api/AutoDealership.Api.csproj src/AutoDealership.Api/

RUN dotnet restore src/AutoDealership.Api/AutoDealership.Api.csproj

COPY src/ src/
RUN dotnet publish src/AutoDealership.Api/AutoDealership.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AutoDealership.Api.dll"]
