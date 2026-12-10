FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY Startup_IELTS/Startup_IELTS.csproj Startup_IELTS/
RUN dotnet restore Startup_IELTS/Startup_IELTS.csproj
COPY Startup_IELTS/ Startup_IELTS/
RUN dotnet publish Startup_IELTS/Startup_IELTS.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish/ ./
COPY --from=build /src/Startup_IELTS/Listening/exercise-images/ ./listening/exercise-images/
USER $APP_UID
CMD ["sh", "-c", "exec dotnet Startup_IELTS.dll --urls http://0.0.0.0:${PORT:-8080}"]
