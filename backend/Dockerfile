FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY HousingApp.sln ./
COPY src/HousingApp.Domain/HousingApp.Domain.csproj src/HousingApp.Domain/
COPY src/HousingApp.Application/HousingApp.Application.csproj src/HousingApp.Application/
COPY src/HousingApp.Infrastructure/HousingApp.Infrastructure.csproj src/HousingApp.Infrastructure/
COPY src/HousingApp.Api/HousingApp.Api.csproj src/HousingApp.Api/

RUN dotnet restore src/HousingApp.Api/HousingApp.Api.csproj

COPY src/ src/
RUN dotnet publish src/HousingApp.Api/HousingApp.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
EXPOSE 8080
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "HousingApp.Api.dll"]
