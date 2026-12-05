FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /source
COPY InovElas.Api.csproj ./
RUN dotnet restore
COPY . ./
RUN dotnet publish -c Release -o /app/publish --no-restore
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
RUN useradd -u 10001 --create-home inovelas && mkdir -p /app/uploads && chown inovelas:inovelas /app/uploads
COPY --from=build /app/publish ./
USER inovelas
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "InovElas.Api.dll"]
