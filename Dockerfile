# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first, against the project files only, so the layer caches across source edits.
COPY src/api/FleetManagement/FleetManagement.csproj src/api/FleetManagement/
RUN dotnet restore src/api/FleetManagement/FleetManagement.csproj

COPY src/api/FleetManagement/ src/api/FleetManagement/
RUN dotnet publish src/api/FleetManagement/FleetManagement.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Test stage — the whole solution and its test projects, so `dotnet test` runs
# inside the container and the checker's fresh clone behaves like the developer's machine.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS test
WORKDIR /src

COPY FleetManagement.slnx ./
COPY src/api/FleetManagement/FleetManagement.csproj src/api/FleetManagement/
COPY src/tests/FleetManagement.Tests/FleetManagement.Tests.csproj src/tests/FleetManagement.Tests/
COPY src/tests/FleetManagement.Api.Tests/FleetManagement.Api.Tests.csproj src/tests/FleetManagement.Api.Tests/
RUN dotnet restore FleetManagement.slnx

COPY src/ src/
COPY coverlet.runsettings coverlet.runsettings
# The committed OpenAPI document. The drift test compares it against the document the running
# application generates, so the file has to be in the image — without it the test cannot tell
# whether the two have drifted apart.
COPY docs/api/openapi.yaml docs/api/openapi.yaml
# The default runs the whole suite and writes a coverage report. The report
# directory is relative on purpose: an absolute path is rewritten by Git Bash on
# Windows before it ever reaches the container. The runsettings excludes the
# generated EF Core migrations from the report.
ENTRYPOINT ["dotnet", "test", "FleetManagement.slnx", "--collect:XPlat Code Coverage", "--settings:coverlet.runsettings", "--results-directory:coverage"]

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Run as a non-root user; the image ships an app user in the .NET 8+ base images.
USER app

COPY --from=build /app/publish .

EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080

ENTRYPOINT ["dotnet", "FleetManagement.dll"]
