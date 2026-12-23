FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG LIFEOS_BUILD_ID=local
WORKDIR /src

COPY LifeOS.slnx ./
COPY src/LifeOS.Domain/LifeOS.Domain.csproj src/LifeOS.Domain/
COPY src/LifeOS.Application/LifeOS.Application.csproj src/LifeOS.Application/
COPY src/LifeOS.Infrastructure/LifeOS.Infrastructure.csproj src/LifeOS.Infrastructure/
COPY src/LifeOS.Api/LifeOS.Api.csproj src/LifeOS.Api/
RUN dotnet restore src/LifeOS.Api/LifeOS.Api.csproj

COPY src/ src/
RUN dotnet publish src/LifeOS.Api/LifeOS.Api.csproj \
    --configuration Release \
    --no-restore \
    --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
# Every storage folder belongs to the app user: a new named volume copies this ownership.
# No VOLUME instruction: it would hide a missing mount behind an anonymous volume, lost on
# recreate. docker-compose.yaml mounts a named volume on each folder and the API refuses to
# start when one is missing (StorageVolumes).
RUN mkdir -p /data/receipts /data/foods /data/sports /data/tasks /data/books /data/screen /data/games /data/videogames /data/notes /data/health /data/dataprotection \
    && chown -R app:app /data/receipts /data/foods /data/sports /data/tasks /data/books /data/screen /data/games /data/videogames /data/notes /data/health /data/dataprotection
ARG LIFEOS_BUILD_ID=local
ARG LIFEOS_BUILD_NUMBER
ARG LIFEOS_RUN_ID
ARG LIFEOS_RUN_ATTEMPT
ARG LIFEOS_BUILD_REPOSITORY
ARG LIFEOS_BUILD_SERVER_URL
ARG LIFEOS_BUILD_WORKFLOW
WORKDIR /app

COPY --from=build /app/publish .
USER app

ENV ASPNETCORE_HTTP_PORTS=8080
ENV LifeOS__BuildId=${LIFEOS_BUILD_ID}
ENV LifeOS__BuildNumber=${LIFEOS_BUILD_NUMBER}
ENV LifeOS__RunId=${LIFEOS_RUN_ID}
ENV LifeOS__RunAttempt=${LIFEOS_RUN_ATTEMPT}
ENV LifeOS__Repository=${LIFEOS_BUILD_REPOSITORY}
ENV LifeOS__ServerUrl=${LIFEOS_BUILD_SERVER_URL}
ENV LifeOS__Workflow=${LIFEOS_BUILD_WORKFLOW}
EXPOSE 8080
# Shown by `docker ps` and Portainer. The image has no curl: bash speaks HTTP itself.
HEALTHCHECK --interval=30s --timeout=6s --start-period=120s --start-interval=3s --retries=3 \
    CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /healthz HTTP/1.1\\r\\nHost: localhost\\r\\nConnection: close\\r\\n\\r\\n' >&3 && IFS= read -r line <&3 && [[ $line == *' 200 '* ]]"]
ENTRYPOINT ["dotnet", "LifeOS.Api.dll"]
