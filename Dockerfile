FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY AccessFlow/AccessFlow.csproj AccessFlow/
RUN dotnet restore AccessFlow/AccessFlow.csproj
COPY AccessFlow/ AccessFlow/
RUN dotnet publish AccessFlow/AccessFlow.csproj -c Release -o /app/publish --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 ASPNETCORE_ENVIRONMENT=Production ConnectionStrings__AccessFlow="Data Source=/tmp/accessflow.db"
USER root
RUN apt-get update \
    && apt-get upgrade -y \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /app/publish .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet","AccessFlow.dll"]
