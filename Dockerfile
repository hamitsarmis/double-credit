# syntax=docker/dockerfile:1
# One Dockerfile for all three services. Pick the project with a build argument:
#   docker build --build-arg PROJECT=Payments.Ledger -t ledger .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /repo
COPY Directory.Build.props ./
COPY src/ src/
# The cache mount keeps downloaded NuGet packages between builds; it is not part of the image.
# sharing=locked: the three images build in parallel and must not restore into it at once.
RUN --mount=type=cache,target=/root/.nuget/packages,sharing=locked \
    dotnet publish "src/${PROJECT}" -c Release -o /out

# Runtime image: no SDK, no source. aspnet (not runtime) so the same base serves the Api too.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG PROJECT
WORKDIR /app
COPY --from=build /out .
# The .NET images ship a non-root user; APP_UID is defined by the base image.
USER $APP_UID
ENV APP_DLL=${PROJECT}.dll
# exec replaces the shell, so dotnet is PID 1 and receives SIGTERM directly on shutdown.
ENTRYPOINT ["sh", "-c", "exec dotnet \"$APP_DLL\" \"$@\"", "--"]
