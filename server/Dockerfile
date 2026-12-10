# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props Hollow.slnx ./
COPY src/Hollow.Server/Hollow.Server.csproj src/Hollow.Server/
RUN dotnet restore src/Hollow.Server/Hollow.Server.csproj

COPY src/ src/
RUN dotnet publish src/Hollow.Server/Hollow.Server.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# Npgsql probes for Kerberos (GSSAPI) support and logs an error if the library is missing.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .

# Uploaded files. Mount a volume here to keep them.
RUN mkdir /data && chown $APP_UID /data
VOLUME /data

ENV ASPNETCORE_HTTP_PORTS=8080
ENV Attachments__Path=/data
EXPOSE 8080
USER $APP_UID

ENTRYPOINT ["dotnet", "Hollow.Server.dll"]
