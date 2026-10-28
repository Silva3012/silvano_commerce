# Build context is the `backend/` folder (sibling project references), e.g.:
#   docker build -f SilvanoCommerce.Api/Dockerfile -t silvano-commerce-api .
# run from backend/.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY SilvanoCommerce.Domain/*.csproj SilvanoCommerce.Domain/
COPY SilvanoCommerce.Application/*.csproj SilvanoCommerce.Application/
COPY SilvanoCommerce.Infrastructure/*.csproj SilvanoCommerce.Infrastructure/
COPY SilvanoCommerce.Api/*.csproj SilvanoCommerce.Api/
RUN dotnet restore SilvanoCommerce.Api/SilvanoCommerce.Api.csproj

COPY SilvanoCommerce.Domain/ SilvanoCommerce.Domain/
COPY SilvanoCommerce.Application/ SilvanoCommerce.Application/
COPY SilvanoCommerce.Infrastructure/ SilvanoCommerce.Infrastructure/
COPY SilvanoCommerce.Api/ SilvanoCommerce.Api/
RUN dotnet publish SilvanoCommerce.Api/SilvanoCommerce.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "SilvanoCommerce.Api.dll"]
