FROM node:22-alpine AS frontend-build
WORKDIR /workspace/frontend
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS api-build
WORKDIR /workspace
COPY . ./
RUN dotnet publish src/CVFlow.Api/CVFlow.Api.csproj --configuration Release --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000
COPY --from=api-build /app/publish ./
COPY --from=frontend-build /workspace/frontend/dist ./wwwroot
ENTRYPOINT ["dotnet", "CVFlow.Api.dll"]
