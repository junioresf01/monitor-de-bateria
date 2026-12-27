Mostra a bateria do mouse e do fone na barra de tarefas do Windows, ao lado da seta da bandeja.

> **Testado com Attack Shark X11 e Baseus AeQur GH02.** Outros mouses Attack Shark: **experimental, não testado.**

## Qual baixar

| Arquivo | Para quem |
|---|---|
| `MonitorBateria-completo.exe` | A maioria das pessoas. Roda direto, sem instalar nada (~58 MB). |
| `MonitorBateria-leve.exe` | Quem já tem o [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) instalado (~26 MB). |

## Como usar

1. Coloque o `.exe` numa pasta fixa, por exemplo `Documentos\MonitorBateria`. Ele cria o `config.json` nessa mesma pasta.
2. Execute. Na primeira vez ele se registra para iniciar com o Windows.
3. Botão direito na faixa: tempo restante estimado de cada aparelho, "Iniciar com o Windows", "Abrir log", "Desinstalar" e "Sair". O app lembra o ritmo de descarga entre execuções: ao reiniciar, se o aparelho não foi carregado, o tempo restante aparece logo na primeira leitura.
4. "Desinstalar" remove o início com o Windows, as configurações e o registro; o `.exe` você apaga depois.

**Mouse parado ou desligado** (com o receptor no PC): a faixa mostra o último valor em cinza, em vez de `--`. Durante a carga, o mouse repete o número de quando começou a carregar; o valor real aparece ao tirá-lo da carga.

O app grava as leituras das últimas 24 h em `MonitorBateria.log`, na mesma pasta. Se algo estranho aparecer na faixa, anote a hora e mande esse arquivo numa issue.

O Windows pode mostrar o aviso "O Windows protegeu o computador", porque o executável não tem assinatura digital. Clique em **Mais informações → Executar assim mesmo**.

Configuração, aparelhos suportados e limitações: veja o [README](https://github.com/junioresf01/monitor-de-bateria#readme).
