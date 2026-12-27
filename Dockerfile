# Build the .NET 10 API.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source

# Copy the application projects. The API project references Application and Infrastructure.
COPY src/ ./src/

RUN dotnet restore "src/ApiNavigator.Api/ApiNavigator.Api.csproj"
RUN dotnet publish "src/ApiNavigator.Api/ApiNavigator.Api.csproj" \
    --configuration Release \
    --no-restore \
    --output /app/publish

# Run the published API using the smaller ASP.NET Core runtime image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

# Render web services use port 10000 by default.
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "ApiNavigator.Api.dll"]
