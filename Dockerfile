# ── NutriStock Backend (.NET 8) — çok aşamalı üretim imajı ──
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Önce sadece proje dosyaları → katman önbelleği (kaynak değişince restore tekrar çalışmaz)
COPY NutriStock.sln ./
COPY NutriStock.Domain/*.csproj         NutriStock.Domain/
COPY NutriStock.Application/*.csproj     NutriStock.Application/
COPY NutriStock.Infrastructure/*.csproj  NutriStock.Infrastructure/
COPY NutriStock.WebAPI/*.csproj          NutriStock.WebAPI/
RUN dotnet restore NutriStock.WebAPI/NutriStock.WebAPI.csproj

# Kaynağı kopyala + yayınla
COPY NutriStock.Domain/          NutriStock.Domain/
COPY NutriStock.Application/     NutriStock.Application/
COPY NutriStock.Infrastructure/  NutriStock.Infrastructure/
COPY NutriStock.WebAPI/          NutriStock.WebAPI/
RUN dotnet publish NutriStock.WebAPI/NutriStock.WebAPI.csproj -c Release -o /app --no-restore

# ── Çalışma imajı (küçük, SDK'sız) ──
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app .
EXPOSE 5175
ENV ASPNETCORE_URLS=http://+:5175
# Bağlantı dizesi ve JWT anahtarı compose/ortam değişkeninden gelir:
#   ConnectionStrings__DefaultConnection , Jwt__Key
ENTRYPOINT ["dotnet", "NutriStock.WebAPI.dll"]
