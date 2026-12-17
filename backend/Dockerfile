# Builds and runs the GrassrootsFootball API. Used by Render (see render.yaml at the repo root).
# Build context: the backend folder.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the package layer is cached between builds.
COPY GrassrootsFootball.API/GrassrootsFootball.API.csproj GrassrootsFootball.API/
COPY GrassrootsFootball.Application/GrassrootsFootball.Application.csproj GrassrootsFootball.Application/
COPY GrassrootsFootball.Domain/GrassrootsFootball.Domain.csproj GrassrootsFootball.Domain/
COPY GrassrootsFootball.Infrastructure/GrassrootsFootball.Infrastructure.csproj GrassrootsFootball.Infrastructure/
RUN dotnet restore GrassrootsFootball.API/GrassrootsFootball.API.csproj

COPY GrassrootsFootball.API/ GrassrootsFootball.API/
COPY GrassrootsFootball.Application/ GrassrootsFootball.Application/
COPY GrassrootsFootball.Domain/ GrassrootsFootball.Domain/
COPY GrassrootsFootball.Infrastructure/ GrassrootsFootball.Infrastructure/
RUN dotnet publish GrassrootsFootball.API/GrassrootsFootball.API.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

# Never Development in a container: no sample data, no default administrator, no Swagger.
ENV ASPNETCORE_ENVIRONMENT=Production

# The SQLite file lives on a mounted disk so it survives restarts and redeploys (render.yaml
# mounts one at /var/data). The folder is created here so a local `docker run` also works.
RUN mkdir -p /var/data && chown app:app /var/data
ENV ConnectionStrings__DefaultConnection="Data Source=/var/data/grassrootsfootball.db"

USER app

# Render passes the port to listen on in PORT; 8080 when run elsewhere.
CMD ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet GrassrootsFootball.API.dll"]
