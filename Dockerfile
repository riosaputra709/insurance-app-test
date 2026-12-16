# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

# Restore first, so this layer is cached when only source code changes.
COPY InsuranceApp.sln ./
COPY src/InsuranceApp.Domain/*.csproj src/InsuranceApp.Domain/
COPY src/InsuranceApp.Application/*.csproj src/InsuranceApp.Application/
COPY src/InsuranceApp.Infrastructure/*.csproj src/InsuranceApp.Infrastructure/
COPY src/InsuranceApp.Api/*.csproj src/InsuranceApp.Api/
RUN dotnet restore src/InsuranceApp.Api/InsuranceApp.Api.csproj

COPY src/ src/
RUN dotnet publish src/InsuranceApp.Api/InsuranceApp.Api.csproj -c Release -o /app --no-restore

# ---- runtime ----
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "InsuranceApp.Api.dll"]
