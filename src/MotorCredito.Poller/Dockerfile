FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json ./
COPY Directory.Build.props ./
COPY Directory.Packages.props ./
COPY src/MotorCredito.Poller/MotorCredito.Poller.csproj src/MotorCredito.Poller/
RUN dotnet restore src/MotorCredito.Poller/MotorCredito.Poller.csproj

COPY src/MotorCredito.Poller/ src/MotorCredito.Poller/
WORKDIR /src/src/MotorCredito.Poller
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
USER 10001
ENTRYPOINT ["dotnet", "MotorCredito.Poller.dll"]
