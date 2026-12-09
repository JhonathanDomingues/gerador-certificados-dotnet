#!/usr/bin/env bash
# Regenera todas as imagens de docs/ a partir de execuções reais do projeto:
#   1. samples/participantes.xlsx (a partir do CSV)
#   2. certificados e crachás renderizados pelo próprio QuestPDF (GenerateImages)
#   3. planilha + relatório (lote enviado à API de verdade) e a UI da OpenAPI, via Playwright
#
# Requisitos: .NET 10 SDK e um Python com playwright instalado
#   (pip install playwright && python -m playwright install chromium).
# Variáveis opcionais: PYTHON (padrão: python3), PORTA (padrão: 5080).
set -euo pipefail

RAIZ="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
PYTHON="${PYTHON:-python3}"
PORTA="${PORTA:-5080}"
URL="http://localhost:${PORTA}"
TMP="$(mktemp -d)"
API_PID=""

limpar() {
  if [[ -n "$API_PID" ]]; then kill "$API_PID" 2>/dev/null || true; fi
  rm -rf "$TMP"
}
trap limpar EXIT

cd "$RAIZ"
dotnet build GeradorCertificados.sln -c Release --nologo -v quiet

echo "==> Amostras e imagens dos templates"
dotnet run -c Release --no-build --project tools/GeradorCertificados.Ferramentas -- amostras samples
dotnet run -c Release --no-build --project tools/GeradorCertificados.Ferramentas -- imagens samples docs

echo "==> Subindo a API em ${URL}"
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="$URL" \
  dotnet run -c Release --no-build --no-launch-profile --project src/GeradorCertificados.Api >"$TMP/api.log" 2>&1 &
API_PID=$!
for _ in $(seq 1 60); do
  curl -fsS "$URL/health" >/dev/null 2>&1 && break
  sleep 0.5
done
curl -fsS "$URL/health" >/dev/null || { cat "$TMP/api.log"; exit 1; }

echo "==> Enviando o lote de exemplo"
curl -fsS -o "$TMP/lote.zip" \
  -F arquivo=@samples/participantes.csv \
  -F nomeEvento="Semana de Tecnologia e Inovação 2026" -F cargaHoraria=20 -F data=2026-11-14 \
  -F local="Goiânia (GO)" -F assinante="Marina Vasconcelos Prado" \
  -F cargoAssinante="Diretora Acadêmica" -F template=classico \
  "$URL/certificados/lote"

echo "==> Capturas com Playwright"
"$PYTHON" scripts/capturas.py "$URL" samples/participantes.csv "$TMP/lote.zip" docs

echo "Pronto. Imagens em docs/."
