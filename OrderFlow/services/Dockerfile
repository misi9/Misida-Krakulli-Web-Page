FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG SERVICE
WORKDIR /src
COPY ${SERVICE}/${SERVICE}.csproj ./
RUN dotnet restore "${SERVICE}.csproj"
COPY ${SERVICE}/ ./
RUN dotnet publish "${SERVICE}.csproj" -c Release --no-restore -o /app /p:AssemblyName=OrderFlow.Service

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir /data && chown "$APP_UID" /data
USER $APP_UID
ENTRYPOINT ["dotnet", "OrderFlow.Service.dll"]
