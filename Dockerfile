
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy the project file and restore dependencies
COPY ["ElMafioso.Web/ElMafioso.Web.csproj", "ElMafioso.Web/"]
RUN dotnet restore "ElMafioso.Web/ElMafioso.Web.csproj"

# Copy the rest of the source code
COPY . .
WORKDIR /src/ElMafioso.Web

# Publish the application
RUN dotnet publish "ElMafioso.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:${PORT:-8080}

EXPOSE 8080

ENTRYPOINT ["dotnet", "ElMafioso.Web.dll"]
