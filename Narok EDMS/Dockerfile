FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY NarokEdms.sln ./
COPY src/NarokEdms.Domain/NarokEdms.Domain.csproj src/NarokEdms.Domain/
COPY src/NarokEdms.Application/NarokEdms.Application.csproj src/NarokEdms.Application/
COPY src/NarokEdms.Infrastructure/NarokEdms.Infrastructure.csproj src/NarokEdms.Infrastructure/
COPY src/NarokEdms.Api/NarokEdms.Api.csproj src/NarokEdms.Api/
RUN dotnet restore src/NarokEdms.Api/NarokEdms.Api.csproj

COPY src/ src/
RUN dotnet publish src/NarokEdms.Api/NarokEdms.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "NarokEdms.Api.dll"]

