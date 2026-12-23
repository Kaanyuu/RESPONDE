FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Responde.csproj .
RUN dotnet restore Responde.csproj
COPY . .
RUN dotnet publish Responde.csproj -c Release -o /out --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
# Npgsql looks for this library when it connects
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
COPY --from=build /out .
# Trust Railway's HTTPS proxy so redirects and login cookies see https
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
CMD ["sh", "-c", "exec dotnet Responde.dll --urls http://0.0.0.0:${PORT:-8080}"]
