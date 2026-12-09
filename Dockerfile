# syntax=docker/dockerfile:1

# ---------- build ----------
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG TARGETARCH
WORKDIR /src

# Restaura primeiro só com os .csproj: a camada de pacotes fica em cache entre builds.
COPY Directory.Build.props Directory.Packages.props ./
COPY src/GeradorCertificados.Core/GeradorCertificados.Core.csproj src/GeradorCertificados.Core/
COPY src/GeradorCertificados.Api/GeradorCertificados.Api.csproj src/GeradorCertificados.Api/
RUN dotnet restore src/GeradorCertificados.Api/GeradorCertificados.Api.csproj -a $TARGETARCH

COPY src/ src/
RUN dotnet publish src/GeradorCertificados.Api/GeradorCertificados.Api.csproj \
      -c Release -a $TARGETARCH --no-restore -o /app /p:UseAppHost=false

# ---------- runtime ----------
# Chiseled (Ubuntu sem shell nem gerenciador de pacotes), variante "extra" por causa do ICU:
# as datas por extenso ("14 de novembro de 2026") usam a cultura pt-BR.
# O QuestPDF não precisa de fontconfig nem de fontes do sistema: as fontes vão embarcadas
# no assembly, e a lib nativa só depende de libc, libstdc++, libgcc e zlib (presentes na imagem).
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra AS final
WORKDIR /app
COPY --from=build /app .

ENV ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0
EXPOSE 8080

# Usuário não-root (UID 1654, já definido na imagem base).
USER $APP_UID

# A imagem não tem curl: o próprio binário faz a checagem (modo --healthcheck).
HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD ["dotnet", "GeradorCertificados.Api.dll", "--healthcheck"]

ENTRYPOINT ["dotnet", "GeradorCertificados.Api.dll"]
