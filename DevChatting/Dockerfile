# Use the official .NET 8 runtime as base image
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS base
WORKDIR /app
EXPOSE 8080

# Use the .NET 8 SDK for building
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["DevChatting.csproj", "."]
RUN dotnet restore "DevChatting.csproj"
COPY . .
WORKDIR "/src"
RUN dotnet build "DevChatting.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "DevChatting.csproj" -c Release -o /app/publish

# Final stage
FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "DevChatting.dll"]