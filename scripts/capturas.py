"""Gera docs/planilha.png e docs/swagger.png com Playwright (Chromium headless).

Uso: python scripts/capturas.py <url-da-api> <csv> <zip-do-lote> <pasta-docs>
O ZIP deve ter sido gerado pela própria API (POST /certificados/lote), para que o
relatório exibido na imagem seja o resultado real de uma execução.
"""
import csv
import html
import io
import json
import sys
import zipfile
from pathlib import Path

from playwright.sync_api import sync_playwright


def montar_html_planilha(caminho_csv: Path, relatorio: dict) -> str:
    with caminho_csv.open(encoding="utf-8") as f:
        linhas = list(csv.reader(f, delimiter=";"))
    cabecalho, dados = linhas[0], linhas[1:]
    linhas_com_erro = {e["linha"] for e in relatorio["erros"]}
    por_linha = {c["linha"]: c for c in relatorio["certificados"]}
    e = html.escape

    corpo = []
    for i, valores in enumerate(dados, start=2):
        classe = "erro" if i in linhas_com_erro else ""
        celulas = "".join(f"<td>{e(v)}</td>" for v in valores)
        status = (
            '<td class="st st-erro">inválida</td>' if i in linhas_com_erro
            else f'<td class="st st-ok">{e(por_linha[i]["arquivo"])}</td>'
        )
        corpo.append(f'<tr class="{classe}"><th>{i}</th>{celulas}{status}</tr>')

    erros = "".join(
        f'<li><span class="campo">{e(x["campo"])}</span>{e(x["mensagem"])}</li>' for x in relatorio["erros"]
    )
    linha_erro = ", ".join(str(n) for n in sorted(linhas_com_erro))
    colunas = "".join(f"<th>{e(c)}</th>" for c in cabecalho)
    letras = "".join(f"<th>{chr(65 + i)}</th>" for i in range(len(cabecalho) + 1))

    return f"""<!doctype html><html lang="pt-BR"><head><meta charset="utf-8"><style>
    * {{ box-sizing: border-box; }}
    body {{ margin: 0; padding: 36px; width: max-content; background: #eef0f5; font-family: 'Inter', 'Segoe UI', system-ui, sans-serif; color: #1e2230; }}
    .grade {{ display: grid; grid-template-columns: max-content 400px; gap: 28px; align-items: start; }}
    .cartao {{ background: #fff; border-radius: 14px; box-shadow: 0 10px 30px rgba(20,25,45,.08); overflow: hidden; }}
    .titulo {{ display: flex; align-items: center; gap: 10px; padding: 14px 18px; border-bottom: 1px solid #e6e8ee; font-weight: 600; font-size: 14px; }}
    .titulo .tag {{ margin-left: auto; font-size: 11px; font-weight: 600; padding: 3px 8px; border-radius: 6px; background: #e8f3ee; color: #107c41; }}
    .xls {{ width: 18px; height: 18px; border-radius: 4px; background: #107c41; color: #fff; font-size: 11px; display: grid; place-items: center; font-weight: 700; }}
    table {{ border-collapse: collapse; width: 100%; font-size: 12.5px; }}
    thead.letras th {{ background: #f3f4f7; color: #8a8f9c; font-weight: 500; font-size: 11px; padding: 4px; border: 1px solid #e3e5ea; }}
    thead.campos th {{ background: #f8f9fb; text-align: left; padding: 7px 10px; border: 1px solid #e3e5ea; font-weight: 700; }}
    tbody th, thead th:first-child {{ background: #f3f4f7; color: #8a8f9c; font-weight: 500; width: 34px; text-align: center; border: 1px solid #e3e5ea; font-size: 11px; }}
    td {{ padding: 7px 10px; border: 1px solid #eceef2; white-space: nowrap; }}
    tr.erro td {{ background: #fdecec; color: #b42318; }}
    td.st {{ font-size: 11px; font-family: ui-monospace, 'Cascadia Code', monospace; }}
    td.st-ok {{ color: #047857; }}
    td.st-erro {{ font-weight: 700; }}
    .relatorio {{ padding: 18px; }}
    .numeros {{ display: grid; grid-template-columns: repeat(3, 1fr); gap: 10px; margin-bottom: 16px; }}
    .numero {{ background: #f6f7fa; border-radius: 10px; padding: 12px; }}
    .numero b {{ display: block; font-size: 26px; line-height: 1.1; }}
    .numero span {{ font-size: 11px; color: #6b7080; text-transform: uppercase; letter-spacing: .05em; }}
    .numero.ok b {{ color: #047857; }} .numero.erro b {{ color: #b42318; }}
    h3 {{ font-size: 13px; margin: 6px 0 10px; }}
    ul {{ list-style: none; margin: 0; padding: 0; font-size: 12.5px; }}
    li {{ padding: 8px 10px; border-left: 3px solid #b42318; background: #fdf5f5; margin-bottom: 6px; border-radius: 0 6px 6px 0; }}
    .campo {{ display: inline-block; font-family: ui-monospace, monospace; font-size: 11px; background: #fff; border: 1px solid #f1c7c4; color: #b42318; border-radius: 4px; padding: 0 5px; margin-right: 8px; }}
    pre {{ margin: 14px 0 0; font-size: 10.5px; background: #1e2230; color: #d6d9e3; padding: 12px; border-radius: 8px; white-space: pre-wrap; word-break: break-word; }}
    </style></head><body><div class="grade">
    <div class="cartao"><div class="titulo"><span class="xls">X</span>samples/participantes.csv<span class="tag">{len(dados)} linhas</span></div>
      <table><thead class="letras"><tr><th></th>{letras}</tr></thead>
      <thead class="campos"><tr><th>1</th>{colunas}<th>resultado</th></tr></thead>
      <tbody>{''.join(corpo)}</tbody></table></div>
    <div class="cartao"><div class="titulo">relatorio.json <span class="tag" style="background:#eef0fb;color:#3b45a8">dentro do ZIP</span></div>
      <div class="relatorio">
        <div class="numeros">
          <div class="numero"><b>{relatorio['totalLinhas']}</b><span>linhas</span></div>
          <div class="numero ok"><b>{relatorio['certificadosGerados']}</b><span>PDFs</span></div>
          <div class="numero erro"><b>{relatorio['linhasInvalidas']}</b><span>inválida</span></div>
        </div>
        <h3>Erros da linha {linha_erro}</h3><ul>{erros}</ul>
        <pre>{e(json.dumps(relatorio['erros'][0], ensure_ascii=False, indent=2))}</pre>
      </div></div>
    </div></body></html>"""


def main() -> None:
    url_api, caminho_csv, caminho_zip, pasta_docs = sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3]), Path(sys.argv[4])
    with zipfile.ZipFile(io.BytesIO(caminho_zip.read_bytes())) as z:
        relatorio = json.loads(z.read("relatorio.json"))

    with sync_playwright() as p:
        navegador = p.chromium.launch()

        pagina = navegador.new_page(viewport={"width": 1900, "height": 700}, device_scale_factor=1.5)
        pagina.set_content(montar_html_planilha(caminho_csv, relatorio))
        pagina.locator(".grade").screenshot(path=str(pasta_docs / "planilha.png"))

        pagina = navegador.new_page(viewport={"width": 1440, "height": 900}, device_scale_factor=1.5)
        pagina.goto(f"{url_api}/scalar/v1", wait_until="networkidle")
        # Abre a operação principal (lote de certificados) para a captura mostrar o formulário.
        pagina.get_by_text("Certificados", exact=True).first.click()
        pagina.get_by_text("Gera certificados em lote a partir de uma planilha").first.click()
        pagina.wait_for_timeout(1500)
        pagina.screenshot(path=str(pasta_docs / "swagger.png"))

        navegador.close()
    print(f"Gerado: {pasta_docs / 'planilha.png'}")
    print(f"Gerado: {pasta_docs / 'swagger.png'}")


if __name__ == "__main__":
    main()
