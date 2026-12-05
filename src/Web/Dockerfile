FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY Directory.Build.props .editorconfig ./
COPY src/Contracts/Contracts.csproj src/Contracts/
COPY src/Web/Web.csproj src/Web/
RUN dotnet restore src/Web/Web.csproj -a $TARGETARCH
COPY src/Contracts/ src/Contracts/
COPY src/Web/ src/Web/
RUN dotnet publish src/Web/Web.csproj -c Release -a $TARGETARCH -o /app/publish --no-restore -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
ENTRYPOINT ["dotnet", "Web.dll"]
