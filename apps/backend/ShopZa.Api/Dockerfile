FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY apps/backend apps/backend
RUN dotnet restore apps/backend/ShopZa.Api/ShopZa.Api.csproj
RUN dotnet publish apps/backend/ShopZa.Api/ShopZa.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# Run as the non-root user that the aspnet image provides.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ShopZa.Api.dll"]
