# Configuração, releases e outros mouses — Design

Data: 2026-12-08 · Aprovado pelo usuário na conversa.

## Por quê

O projeto ficou público no GitHub. Para outras pessoas usarem: ajustar sem recompilar, baixar pronto e,
se possível, usar com outros mouses Attack Shark.

## Decisões

**Configuração (`config.json` ao lado do `.exe`)**
- Criado com os valores padrão na primeira execução, se não existir:
  `limiteVermelho` 20, `atualizarACadaSegundos` 60, `fone` "Baseus AeQur GH02", `mouse` true.
- `"fone": null` ou `"mouse": false` escondem aquele aparelho da faixa.
- Arquivo com erro → usa os padrões e não sobrescreve o arquivo do usuário. Valor fora da faixa → padrão daquele campo.
  Faixas válidas (decisão de Claude): limite 1–99; intervalo 10–3600 s.
- Vale após reiniciar o app. Menu continua só com "Iniciar com o Windows" e "Sair".
- Códigos USB do mouse não ficam no arquivo.

**Releases**
- GitHub Actions publica ao criar uma tag `v*`: testes, depois dois arquivos na Release —
  `MonitorBateria-completo.exe` (arquivo único, inclui o .NET, ~70 MB) e
  `MonitorBateria-leve.exe` (arquivo único, precisa do .NET 10 Desktop Runtime).
- Primeira versão: `v1.0.0`.
- Notas de cada versão: "Testado com Attack Shark X11 e Baseus AeQur GH02. Outros mouses Attack Shark: experimental, não testado."

**Outros mouses Attack Shark (experimental, não testado)**
- Aceitar a mensagem de bateria de qualquer modelo (o byte 1 identifica o modelo; `0x55` = X11).
- Procurar, nesta ordem, os códigos `1D57:FA55` (X11 no cabo), `1D57:FA65` (visto no software oficial, uso desconhecido)
  e `1D57:FA60` (receptor). O app continua só lendo.
- README e notas de versão dizem claramente que só o X11 foi testado.

## Fora do escopo
Telas de configuração, recarregar sem reiniciar, outros fones além do nome configurável.
