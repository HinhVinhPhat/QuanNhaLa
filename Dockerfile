# Bước 1: build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Chỉ copy file project trước để tận dụng cache của Docker khi restore.
COPY QuanNhaLa.csproj ./
RUN dotnet restore QuanNhaLa.csproj

COPY . ./
RUN dotnet publish QuanNhaLa.csproj -c Release -o /app/publish /p:UseAppHost=false

# Bước 2: chạy
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# Chạy bằng user không phải root có sẵn trong image ASP.NET.
USER $APP_UID

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_NOLOGO=1 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

EXPOSE 8080

COPY --from=build /app/publish ./

ENTRYPOINT ["dotnet", "QuanNhaLa.dll"]
