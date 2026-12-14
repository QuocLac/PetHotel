FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/PetHotel.Web/PetHotel.Web.csproj src/PetHotel.Web/
COPY src/PetHotel.Infrastructure/PetHotel.Infrastructure.csproj src/PetHotel.Infrastructure/
RUN dotnet restore src/PetHotel.Web/PetHotel.Web.csproj
COPY src/ src/
RUN dotnet publish src/PetHotel.Web/PetHotel.Web.csproj -c Release --no-restore -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
RUN install -d -m 0700 -o $APP_UID -g $APP_UID /var/lib/pethotel/dpkeys
USER $APP_UID
HEALTHCHECK --interval=30s --timeout=10s --start-period=30s --retries=3 CMD ["dotnet", "PetHotel.Web.dll", "--healthcheck"]
ENTRYPOINT ["dotnet", "PetHotel.Web.dll"]
