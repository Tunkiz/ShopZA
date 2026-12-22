FROM mcr.microsoft.com/dotnet/sdk:10.0.405@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e AS build
WORKDIR /src
COPY apps/backend apps/backend
RUN dotnet restore apps/backend/ShopZa.Api/ShopZa.Api.csproj
RUN dotnet publish apps/backend/ShopZa.Api/ShopZa.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16@sha256:48d998547a4ababd526e52f9d11420393ca8671648025978813ec7f46feae8b4 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
# Run as the non-root user that the aspnet image provides.
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "ShopZa.Api.dll"]
