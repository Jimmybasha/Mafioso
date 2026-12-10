
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy and restore the project
COPY ["ElMafioso.Web/Undercover.Web.csproj", "ElMafioso.Web/"]
RUN dotnet restore "ElMafioso.Web/Undercover.Web.csproj"

# Copy the remaining source code
COPY . .
WORKDIR /src/ElMafioso.Web

# Publish
RUN dotnet publish "Undercover.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Undercover.Web.dll"]
