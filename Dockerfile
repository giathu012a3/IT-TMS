FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY ["ItTms.sln", "./"]
COPY ["src/ItTms/ItTms.csproj", "src/ItTms/"]
RUN dotnet restore "src/ItTms/ItTms.csproj"

COPY . .
WORKDIR /src/src/ItTms
RUN dotnet publish "ItTms.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS final
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:5050
ENV ASPNETCORE_ENVIRONMENT=Production
ENV IT_TMS_DATA_DIR=/data
ENV ConnectionStrings__DefaultConnection="Data Source=/data/ittms.db"
EXPOSE 5050

COPY --from=build /app/publish .
RUN mkdir -p /data/uploads/tickets && chown -R app:app /data /app

USER app

ENTRYPOINT ["dotnet", "ItTms.dll"]
