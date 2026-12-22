# Mouse em repouso: mostrar o último valor

## Por quê

No `MonitorBateria.log` de 2026-12-20/21, 280 de 811 leituras do mouse foram `--` com `FA60 []`: o receptor está no PC, mas o mouse (dormindo, parado ou desligado) não manda nada. A faixa fica `--` por longos períodos, embora o último valor ainda seja bom.

## Comportamento (aprovado pelo usuário)

- **Em repouso** = algum canal do mouse abriu (receptor/cabo presente) mas a leitura não deu valor.
- Faixa: último percentual lido nesta execução do app, **em cinza** (cor de "sem leitura"), mesmo se ≤ 20%.
- Se a última leitura foi de carga, mostra `--`: durante a carga o mouse congela o número (decisão do usuário após a revisão).
- Continua `--`: receptor ausente ("não encontrado"), nenhum valor lido desde que o app abriu, ou a leitura estourou o tempo do controller.
- Menu: `Mouse: 100% · em repouso`.
- A estimativa trata o repouso como leitura nula (não conta como uso; já é a regra).
- Fone sem mudança (continua `--` desligado).
- Registro de diagnóstico: o valor vem marcado, ex.: `→ 100% (repouso)`.

## Abordagens

- **Leitura marcada como antiga (escolhida):** `BatteryReading` ganha `IsStale`; a fonte do mouse devolve o último valor com `IsStale = true`. Apresentação, menu, estimativa e log reagem a essa marca. Muda pouco e é testável.
- Controller lembrar o último valor: não sabe distinguir receptor ausente de mouse mudo.
- Ler o último valor do Registro: valor de outra execução pode estar muito velho.

## Fica a critério de quem implementar

Nomes internos.
