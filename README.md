# Gerador de Certificados (.NET 10)

API em **C# / ASP.NET Core** que gera **certificados de participação e crachás em PDF, em lote, a partir de uma planilha** (CSV ou XLSX). Cada certificado sai com um **código de validação assinado (HMAC)** e um **QR code** que leva a uma página pública de conferência, sem precisar de banco de dados.

```mermaid
flowchart LR
    A["Upload<br/>CSV ou XLSX<br/>+ dados do evento"] --> B["Parser<br/>CsvHelper / ClosedXML<br/>detecção por bytes mágicos"]
    B --> C["Validação<br/>FluentValidation<br/>normalização de nomes"]
    C -->|linhas válidas| D["Código HMAC<br/>+ QR code"]
    C -->|linhas inválidas| R["relatorio.json<br/>erros por linha"]
    D --> E["QuestPDF<br/>template clássico ou moderno<br/>(render em paralelo)"]
    E --> F["ZIP<br/>1 PDF por pessoa"]
    R --> F
    E -.->|"?formato=unico"| G["PDF multipágina"]
```

> Todos os nomes, empresas e e-mails dos exemplos são **fictícios** (domínios `example.com`/`example.org`, reservados pela RFC 2606).

## Resultado

| Template clássico | Template moderno |
|---|---|
| ![Certificado no template clássico](docs/certificado-classico.png) | ![Certificado no template moderno](docs/certificado-moderno.png) |

**Planilha de entrada e relatório do lote.** A linha 9 é inválida de propósito. Ela não derruba o lote: os outros 10 participantes recebem o PDF, e os erros vão para o `relatorio.json` dentro do ZIP.

![Planilha de entrada ao lado do relatório de erros](docs/planilha.png)

**Crachás** (A4, 8 por folha, com linhas de corte, cor por tipo de participante e QR code de contato):

<img src="docs/crachas.png" alt="Folha A4 com grade de crachás" width="520">

**Documentação interativa** (OpenAPI 3.1 + Scalar), em `/scalar/v1`:

![UI da OpenAPI com o endpoint de lote](docs/swagger.png)

Todas as imagens são geradas por execução real do projeto: os certificados e crachás vêm do próprio QuestPDF (`GenerateImages`), e a planilha e a UI são capturadas com Playwright depois de enviar o lote de exemplo à API. Para reproduzir, rode `scripts/gerar-imagens.sh`.

## Por que este projeto

Emitir certificados é uma tarefa recorrente de RH, eventos e educação corporativa, e quase sempre é feita à mão em editor de slides. Este projeto mostra como resolver isso como **engenharia**:

- **Lote tolerante a falhas:** uma linha ruim vira um item no relatório, não um erro 500.
- **Autenticidade sem banco:** o código no PDF é verificável e não pode ser forjado sem a chave.
- **PDF determinístico:** fontes embarcadas, então o resultado é idêntico no notebook, no CI e no contêiner.
- **Pronto para produção:** limites de upload e de linhas, rate limit, ProblemDetails, logs estruturados sem dados pessoais, imagem Docker chiseled não-root com healthcheck e CI com smoke test do contêiner.

## Como rodar

### Com .NET 10

```bash
dotnet test                                   # 80 testes (unidade + integração)
dotnet run --project src/GeradorCertificados.Api --launch-profile http
# abre http://localhost:5080/scalar/v1
```

Em `Development`, a chave HMAC e a URL pública já vêm de `appsettings.Development.json` (chave **só de desenvolvimento**).

### Com Docker

```bash
docker build -t gerador-certificados .
docker run -p 8080:8080 \
  -e CodigoValidacao__Chaves__1="$(openssl rand -base64 32)" \
  -e Publicacao__UrlBase="http://localhost:8080/" \
  gerador-certificados
```

### Com Docker Compose

```bash
cp .env.example .env
sed -i "s|^CHAVE_HMAC=.*|CHAVE_HMAC=$(openssl rand -base64 32)|" .env
docker compose up -d --build
# abre http://localhost:8080/scalar/v1
```

Sem chave configurada, a API **não sobe** (falha na inicialização com uma mensagem explicando como gerar uma). É de propósito: um certificado assinado com chave padrão não prova nada.

### Configuração

| Variável (ou chave do appsettings) | Padrão | Descrição |
|---|---|---|
| `CodigoValidacao__Chaves__{id}` | (vazio) | Segredo HMAC em Base64, com 32 bytes ou mais. Pode haver várias chaves (rotação). |
| `CodigoValidacao__ChaveAtiva` | `1` | Id da chave usada para assinar novos certificados |
| `Publicacao__UrlBase` | `http://localhost:8080/` | URL pública impressa no QR code |
| `Limites__TamanhoMaximoArquivoBytes` | `5242880` (5 MB) | Tamanho máximo da planilha |
| `Limites__MaximoLinhasPorLote` | `500` | Participantes por lote |
| `Limites__RequisicoesPorMinuto` | `30` | Gerações por minuto por IP (`0` desativa) |

## Endpoints

| Método | Rota | Descrição |
|---|---|---|
| `POST` | `/certificados/lote` | Planilha + dados do evento → ZIP (ou PDF único com `?formato=unico`) |
| `POST` | `/certificados` | JSON de um participante → PDF |
| `POST` | `/crachas/lote` | Planilha + evento → PDF A4 com grade de crachás |
| `GET` | `/certificados/validar/{codigo}` | Confere a autenticidade (JSON ou página HTML) |
| `GET` | `/templates` | Lista os templates disponíveis |
| `GET` | `/health` | Health check |
| `GET` | `/scalar/v1`, `/openapi/v1.json` | Documentação interativa e especificação OpenAPI |

### Lote de certificados

```bash
curl -o certificados.zip localhost:5080/certificados/lote \
  -F arquivo=@samples/participantes.csv \
  -F nomeEvento="Semana de Tecnologia e Inovação 2026" \
  -F cargaHoraria=20 -F data=2026-11-14 -F local="Goiânia (GO)" \
  -F assinante="Marina Vasconcelos Prado" -F cargoAssinante="Diretora Acadêmica" \
  -F template=moderno -F corPrimaria="#5B3CC4"

unzip -l certificados.zip
#   001-ana-beatriz-dos-santos-lima.pdf
#   ...
#   010-julia-amaral-dos-reis.pdf
#   relatorio.json
```

Os cabeçalhos `X-Certificados-Gerados: 10` e `X-Linhas-Invalidas: 1` acompanham a resposta. Com `?formato=unico`, o retorno é um PDF de 10 páginas, pronto para imprimir.

Trecho do `relatorio.json`:

```json
{
  "evento": "Semana de Tecnologia e Inovação 2026",
  "template": "moderno",
  "totalLinhas": 11,
  "certificadosGerados": 10,
  "linhasInvalidas": 1,
  "certificados": [
    { "linha": 2, "participante": "Ana Beatriz dos Santos Lima", "email": "ana.lima@example.com",
      "arquivo": "001-ana-beatriz-dos-santos-lima.pdf", "codigoValidacao": "AQEmVgAU..." }
  ],
  "erros": [
    { "linha": 9, "campo": "nome",  "mensagem": "Nome deve ter entre 5 e 100 caracteres." },
    { "linha": 9, "campo": "email", "mensagem": "E-mail em formato inválido." },
    { "linha": 9, "campo": "tipo",  "mensagem": "Tipo 'Visitante' desconhecido. Use: participante, palestrante, organizador ou voluntário." }
  ]
}
```

### Certificado individual

```bash
curl -o certificado.pdf localhost:5080/certificados -H 'content-type: application/json' -d '{
  "participante": { "nome": "MARIA DAS DORES DA SILVA", "email": "maria@example.com", "tipo": "palestrante" },
  "evento": { "nomeEvento": "Workshop de Acessibilidade", "cargaHoraria": 4, "data": "2026-10-03",
              "local": "Recife (PE)", "assinante": "Paulo Andrade", "cargoAssinante": "Coordenador",
              "template": "classico", "corPrimaria": "#7A1F3D" }
}'
```

### Crachás

```bash
curl -o crachas.pdf localhost:5080/crachas/lote \
  -F arquivo=@samples/participantes.xlsx -F nomeEvento="DevSummit Cerrado 2026" \
  -F data=2026-11-14 -F local="Brasília (DF)" -F corPrimaria="#5B3CC4"
```

### Validação

```bash
curl localhost:5080/certificados/validar/AQEmVgAU...
# {"valido":true,"participante":"Ana Beatriz dos Santos Lima","evento":"Semana de Tecnologia e Inovação 2026","data":"2026-11-14","cargaHoraria":20}
```

Ao escanear o QR code, o celular envia `Accept: text/html` e recebe uma página legível ("✓ Certificado autêntico"). Código adulterado → `404`; código malformado → `400`. Os dois casos vêm em `application/problem+json`.

### Erros

Todos os erros seguem a RFC 9457 (ProblemDetails), em português e com `traceId`:

| Situação | Status |
|---|---|
| Campos do evento ou do participante inválidos | `400` com `errors` por campo |
| Planilha ilegível, sem coluna obrigatória ou acima do limite de linhas | `422` |
| Nenhuma linha válida no lote | `422` com a lista `erros` |
| Arquivo acima do limite | `413` |
| Limite de requisições atingido | `429` |

## Formato da planilha

CSV (separador `;`, `,` ou tab, detectado sozinho; UTF-8 ou Latin-1/Windows-1252, como o Excel brasileiro exporta) ou XLSX (primeira aba). A primeira linha é o cabeçalho.

| Coluna | Obrigatória | Sinônimos aceitos | Regras |
|---|---|---|---|
| `nome` | sim | `nome completo`, `participante` | nome e sobrenome, 5 a 100 caracteres, só letras, espaço, hífen e apóstrofo |
| `email` | sim | `e-mail` | formato válido e **único no lote** |
| `empresa` | não | `organização`, `instituição` | até 80 caracteres |
| `tipo` | não | `categoria`, `perfil` | `participante` (padrão), `palestrante`, `organizador`, `voluntário` |

Os cabeçalhos ignoram caixa, acentos e hífens (`E-MAIL` = `email`). Linhas totalmente vazias são ignoradas. Os números de linha do relatório batem com os do Excel (o cabeçalho é a linha 1).

**Normalização de nomes:** `ANA BEATRIZ DOS SANTOS LIMA` → `Ana Beatriz dos Santos Lima`; `eduarda nogueira d'ávila` → `Eduarda Nogueira D'Ávila`; `josé carlos pereira ii` → `José Carlos Pereira II`. As partículas (`da`, `de`, `do`, `das`, `dos`, `e`) ficam em minúsculas, nomes com hífen ou apóstrofo têm cada parte capitalizada e numerais romanos ficam em maiúsculas.

Exemplos: [`samples/participantes.csv`](samples/participantes.csv) e [`samples/participantes.xlsx`](samples/participantes.xlsx). O XLSX é gerado a partir do CSV por `tools/GeradorCertificados.Ferramentas`.

## Código de validação

**Escolha: código autocontido e assinado, sem armazenamento.** O código impresso no PDF (e embutido no QR) é o Base64url de:

```
[versão:1][id da chave:1][dias desde 2000-01-01:2][carga horária:2][participante UTF-8][0x1F][evento UTF-8][HMAC-SHA256 truncado:16]
```

Para validar, a API decodifica, recalcula o HMAC com a chave indicada pelo id e compara em **tempo constante** (`CryptographicOperations.FixedTimeEquals`). Se conferir, devolve os dados que estavam no código.

Por que isso e não um banco ou um arquivo:

- **A API continua sem estado.** Escala horizontalmente, não perde nada ao reiniciar o contêiner e não exige volume nem backup. Um store em memória invalidaria todos os certificados a cada deploy.
- **Não dá para forjar:** mudar um único byte (nome, data, horas) invalida a assinatura. São 128 bits de HMAC, e a única forma de testar palpites é online, contra o rate limit.
- **Rotação de chave:** o id da chave vai dentro do código. Para trocar a chave, adicione uma nova, aponte `ChaveAtiva` para ela e mantenha a antiga para validar o que já foi emitido.
- **Privacidade (LGPD):** o código **não é cifrado**, só assinado. Por isso ele leva apenas o que já está impresso no certificado (nome, evento, data e horas). E-mail e documentos ficam de fora, e a planilha nem tem coluna de CPF.

**Custos assumidos:** o código é longo (~90 caracteres; o QR resolve isso para o usuário final) e **não há revogação**. Revogar exigiria uma lista de códigos revogados, que é o ponto natural para introduzir um armazenamento no futuro.

## Decisões técnicas

- **Minimal API organizada por feature** (`Features/Certificados`, `Features/Crachas`, `Features/Templates`). O `Program.cs` só compõe. Toda a regra de negócio fica no `GeradorCertificados.Core`, sem dependência de ASP.NET, e é testada isoladamente.
- **QuestPDF (licença Community)** com layout fluente. A moldura, o selo, o logotipo fictício e os QR codes são **SVG gerado em código**: vetoriais, nítidos na impressão e sem arquivos de imagem no repositório.
- **Fontes embarcadas** (DM Serif Display, Lato, Montserrat e Great Vibes, todas SIL OFL) e `Settings.UseSystemFonts = false`. O PDF não depende do SO, e a imagem Docker dispensa `fontconfig` e pacotes de fontes.
- **Renderização em paralelo** (`Parallel.ForAsync`): cada certificado é um documento independente. Os PDFs entram no ZIP sem recompressão (já são comprimidos); o `relatorio.json` é comprimido.
- **Detecção de formato pelo conteúdo** (bytes mágicos `PK\x03\x04`), não só pela extensão enviada pelo cliente.
- **Limites em camadas:** Kestrel (`MaxRequestBodySize`), parser multipart (`MultipartBodyLengthLimit`), checagem explícita do arquivo e limite de linhas durante a leitura, que para ao estourar em vez de carregar tudo.
- **URL do QR configurada pelo operador**, nunca derivada do cabeçalho `Host`. Assim um cliente não consegue gerar certificados com QR apontando para outro domínio.
- **Logs estruturados** (JSON em produção, via `LoggerMessage` gerado em compilação) com **contagens e duração, nunca nomes ou e-mails**.
- **Página de validação** com todo o conteúdo passado por `HtmlEncode` (há teste com `<script>` no nome).
- **Build com `-warnaserror`**, analisadores `latest-recommended`, Central Package Management e `dotnet format --verify-no-changes` no CI.
- **Docker:** multi-stage, runtime `aspnet:10.0-noble-chiseled-extra` (sem shell, com ICU para datas em pt-BR), usuário não-root e `HEALTHCHECK` feito pelo próprio binário (`--healthcheck`), sem instalar curl.

## Testes

```bash
dotnet test
```

80 testes, em xUnit + Shouldly, com PdfPig para inspecionar os PDFs:

| Área | O que cobre |
|---|---|
| Leitura de planilha | CSV com `;` e `,`, aspas, Latin-1, BOM, sinônimos de cabeçalho, XLSX em memória e as amostras do repositório, XLSX falso, limite de linhas |
| Validação | cada regra por campo, e-mail duplicado, tipo desconhecido, linha inválida que não derruba as demais |
| Normalização | partículas, apóstrofos, hífens, numerais romanos, espaços extras |
| Código de validação | ida e volta, cada byte adulterado, troca de assinatura entre códigos, outra chave, rotação, código malformado, chave curta |
| PDF | começa com `%PDF-`, contagem de páginas, texto extraído (nome, evento, horas), crachás 8 por página, PNG |
| API (WebApplicationFactory) | upload CSV e XLSX → ZIP com 10 PDFs + relatório; formato único; validação do código emitido; 400/404/413/422/429 em ProblemDetails; HTML da validação; crachás; OpenAPI; falha de inicialização sem chave |

## Estrutura

```
src/GeradorCertificados.Api/          Minimal API
  Features/Certificados|Crachas|Templates   endpoints por feature
  Configuracao/                       DI, opções, limites, rate limit, OpenAPI
  Infraestrutura/                     ProblemDetails, tratamento de exceções, healthcheck
src/GeradorCertificados.Core/         regras de negócio (sem ASP.NET)
  Planilhas/                          leitura de CSV e XLSX
  Validacao/  Normalizacao/           FluentValidation e nomes próprios
  Seguranca/                          código de validação HMAC
  Pdf/                                templates QuestPDF, crachás, QR, desenhos SVG, fontes
  Emissao/                            orquestração do lote, ZIP e relatório
tests/GeradorCertificados.Tests/      unidade e integração
tools/GeradorCertificados.Ferramentas/ gera samples/participantes.xlsx e as imagens de docs/
scripts/                              gerar-imagens.sh e capturas.py (Playwright)
```

## Limitações e próximos passos

- **Sem revogação** de certificados (veja a seção do código de validação).
- O lote é montado em memória: 500 certificados dão ~40 MB. Para lotes muito maiores, o caminho é processar de forma assíncrona (fila + armazenamento de objetos + link de download) em vez de responder na mesma requisição.
- Envio por e-mail não está incluído; o `relatorio.json` já traz e-mail e arquivo de cada participante para alimentar esse passo.
- Rate limit em memória, por instância. Com várias réplicas, use um armazenamento compartilhado ou limite no gateway.
- Templates definidos em código. Um próximo passo seria permitir logotipo e assinatura por upload (imagem), validando tipo e tamanho.

## Licença

MIT. As fontes embarcadas estão sob a SIL Open Font License (textos em `src/GeradorCertificados.Core/Pdf/Fontes/licencas/`). O QuestPDF é usado sob a [licença Community](https://www.questpdf.com/license/), gratuita para empresas com receita anual abaixo de US$ 1 milhão, projetos open source e uso educacional.
# gerador-certificados-dotnet
