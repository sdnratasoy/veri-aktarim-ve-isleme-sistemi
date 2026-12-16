# Çok aşamalı derleme: SDK ile yayınla, çalışma zamanı imajında yalnızca çıktıyı taşı.
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY CustomerImport.sln ./
COPY src/CustomerImport.Domain/CustomerImport.Domain.csproj src/CustomerImport.Domain/
COPY src/CustomerImport.Application/CustomerImport.Application.csproj src/CustomerImport.Application/
COPY src/CustomerImport.Infrastructure/CustomerImport.Infrastructure.csproj src/CustomerImport.Infrastructure/
COPY src/CustomerImport.Api/CustomerImport.Api.csproj src/CustomerImport.Api/
RUN dotnet restore src/CustomerImport.Api/CustomerImport.Api.csproj

COPY src/ src/
RUN dotnet publish src/CustomerImport.Api/CustomerImport.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    Import__StoragePath=/app/data/uploads

RUN mkdir -p /app/data/uploads && chown -R app:app /app/data
USER app
VOLUME ["/app/data"]
EXPOSE 8080

ENTRYPOINT ["dotnet", "CustomerImport.Api.dll"]
