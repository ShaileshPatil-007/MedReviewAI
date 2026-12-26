# One file for all four .NET services. Choose the service with --build-arg PROJECT=Gateway.Api
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG PROJECT
WORKDIR /source
COPY Directory.Build.props global.json ./
COPY src/ src/
RUN dotnet publish "src/$PROJECT/$PROJECT.csproj" --configuration Release --output /app

FROM mcr.microsoft.com/dotnet/aspnet:11.0
ARG PROJECT
ENV APP_DLL=${PROJECT}.dll
WORKDIR /app
COPY --from=build /app .
# The image defines this user. Containers should not run as root.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["sh", "-c", "exec dotnet $APP_DLL"]