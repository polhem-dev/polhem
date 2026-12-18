# Builds the site into an image. From the project folder: docker build -t northwind .
# PROJECT is the project folder inside the build context: `.` when the context is the project folder. The sample in
# the Polhem repository builds from the repository root, since it references the framework's source.
ARG PROJECT=.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN dotnet publish "$PROJECT/Northwind.csproj" -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0
ARG PROJECT
WORKDIR /app
COPY --from=build /out/ ./
# The site adds the framework's default definitions to Define/ when it starts, so the app user owns the folder.
COPY --chown=$APP_UID:$APP_UID ${PROJECT}/Define/ ./Define/
COPY --chown=$APP_UID:$APP_UID ${PROJECT}/Customize/ ./Customize/
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Northwind.dll"]
