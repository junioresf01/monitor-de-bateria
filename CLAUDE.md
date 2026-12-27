# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## O que é

App Windows (WinForms, .NET 10) que fica em segundo plano e desenha uma faixa transparente sobre a barra de tarefas, logo à esquerda da seta da bandeja, com a bateria do mouse **Attack Shark X11** e do fone **Baseus AeQur GH02**. Contorno e número ficam vermelhos em ≤ 20%, `⚡` quando o aparelho está carregando e `--` cinza quando não há leitura confiável. Não há notificações nem tela de configurações. O menu do botão direito tem, no topo, as linhas de tempo restante (cinza, não clicáveis) e, depois de um separador, "Iniciar com o Windows", "Abrir log" (abre o `MonitorBateria.log` no programa padrão), "Desinstalar" (com confirmação) e "Sair". O usuário não quer nada aparecendo ao passar o mouse.

O usuário fala português. Documentação, textos da interface e comentários do código estão em português.

Design: `docs/superpowers/specs/2026-12-06-monitor-de-bateria-design.md` · Protocolo do mouse: `docs/protocolo-mouse.md`

## Comandos

O SDK fica em `C:\Program Files\dotnet`. No Git Bash ele pode não estar no PATH: use `export PATH="$PATH:/c/Program Files/dotnet"`.

```bash
dotnet test                                          # todos os testes (xUnit)
dotnet test --filter MouseSourceTests                # uma classe
dotnet test --filter "FullyQualifiedName~Parse_DockCharging"   # um teste
dotnet build src/MonitorBateria
dotnet publish src/MonitorBateria -c Release -r win-x64 --self-contained false -o publish
dotnet run --project tools/ProtocolProbe -- list     # interfaces HID do mouse (VID 1D57)
dotnet run --project tools/ProtocolProbe -- listen 30   # imprime as mensagens do mouse por 30 s
```

- **Antes de publicar**, encerre o app que está rodando (`Stop-Process -Name MonitorBateria`). O `.exe` em `publish\` fica bloqueado enquanto ele roda.
- O mesmo vale para o `ProtocolProbe`: se um `listen` ainda estiver rodando, o build falha com erro MSB3027.
- **Versões (Releases):** `.github/workflows/release.yml` roda ao enviar uma tag `v*`. Ele testa, gera `MonitorBateria-completo.exe` (arquivo único com o .NET) e `MonitorBateria-leve.exe` (arquivo único, precisa do runtime) e cria a Release com as notas de `.github/release-notes.md`. As notas e o README devem dizer que só o X11 e o GH02 foram testados.
- O app publicado em `publish\MonitorBateria.exe` está registrado para iniciar com o Windows, em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, valor `MonitorBateria`. O marcador de primeira execução fica em `HKCU\Software\MonitorBateria\FirstRunDone`, junto com os valores da estimativa (`Mouse.*`, `Fone.*`).

## Arquitetura

`Program.cs` monta tudo:
- `AppConfigLoader` lê `config.json` ao lado do `.exe` (`AppContext.BaseDirectory`; funciona também no arquivo único). Ele cria o arquivo com os padrões se faltar. Arquivo inválido → padrões, sem sobrescrever. Campo fora da faixa → padrão daquele campo.
- `"mouse": false` ou `"fone": null` passam `null` como fonte ao `MonitorController`. O resultado vem `null`, e a `StripForm` omite aquele aparelho.
- `MonitorController` recebe duas implementações de `IBatterySource` (mouse e fone).
- Um timer de **60 s** chama `RefreshAsync`.
- O resultado vai para `StripForm.UpdateDisplay`.

`StripPresenter` é a única regra de exibição: limiar, `⚡`, `--`, valores fora de 0–100 e leitura em repouso (`BatteryReading.IsStale`: número em cinza, sem `⚡`). Se mudar o comportamento visual, mude aqui e nos testes dele.

- **`MonitorController`** lê as duas fontes em paralelo, com limite de 30 s por leitura. Exceção ou travamento numa fonte vira `null` (`--`) sem afetar a outra.
  - Cada leitura também vai para um `BatteryEstimator` por aparelho. O controller expõe `MenuLines`, e `Program` passa essas linhas para `StripForm.SetInfoLines` a cada atualização.
- **Estimativa** (`Core/BatteryEstimator.cs`):
  - O histórico fica em memória, mas a velocidade de descarga e o menor percentual sem carga desde a última carga vão para `HKCU\Software\MonitorBateria` (`Mouse.PorHora`/`Mouse.UltimoPercentual`, idem `Fone.*`) via `IEstimateStore`/`RegistryEstimateStore`. Ao abrir, a velocidade salva vale até o cálculo próprio ficar pronto, só se o aparelho não foi carregado (leitura carregando ou subida ≥ 3% sobre esse menor percentual a apaga). O estimador não acessa o Registro.
  - Conta só o tempo ligado: um intervalo maior que 10 min entre leituras, ou depois de uma leitura nula, não entra como uso.
  - Usa a janela das últimas 3 h de uso. O cálculo próprio exige 30 min de uso e queda de 3%; até lá vale a última velocidade conhecida (salva ou desta execução) e, sem nenhuma, "calculando…".
  - Uma leitura carregando, ou uma subida de 3% ou mais, zera o histórico.
  - `EstimateText` formata as linhas: horas inteiras a partir de 2 h e blocos de 30 min abaixo disso.
- **Mouse** (`Devices/Mouse`):
  - O protocolo é **passivo**: o mouse envia sozinho, a cada ~2 s, um input report de 5 bytes `03 55 40 <estado> <percentual>` na coleção HID de usage page `0x0A` (MI_02).
  - `AttackSharkMouseSource` percorre `AttackSharkProtocol.ProductIds` nesta ordem: cabo do X11 (`0xFA55`; com o cabo ligado, o receptor fica mudo), `0xFA65` (visto no software oficial, uso desconhecido) e receptor/base (`0xFA60`).
  - O byte 1 da mensagem (modelo; `0x55` = X11) é ignorado de propósito: outros mouses Attack Shark são suporte **experimental, não testado**.
  - Só aceita um valor que chegue **duas vezes seguidas**. Isso descarta a mensagem falsa `01 64` ("100%") que aparece ao conectar ou desconectar.
  - **Em repouso:** se algum canal abriu mas nada veio (log `FA60 []`), devolve o último valor desta execução com `IsStale = true`. Se a última leitura foi de carga, devolve `null` (`--`), porque o número congela durante a carga (decisão do usuário). O menu mostra "em repouso", o estimador recebe `null` e o log marca `(repouso)`. Receptor ausente ou nenhum valor ainda → `null` (`--`).
  - `IHidChannel` separa o HidSharp da lógica. Os testes usam canais falsos e os arquivos `.hex` em `tests/MonitorBateria.Tests/Fixtures/mouse/`, capturados do mouse real.
  - `AttackSharkMouseSource.LastTrace` guarda as mensagens cruas da última leitura ("FA60 [03 55 40 01 52, ...]" por código que abriu, ou "não encontrado"), para o registro de diagnóstico.
- **Fone** (`Devices/Headset`):
  - A bateria vem do nó PnP do serviço Bluetooth Hands-Free AG (UUID `111E`, sob `BTHENUM`), pela propriedade `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`, lida via CfgMgr32 em `PnpDevices`.
  - A conexão vem de `BluetoothDevice.FromBluetoothAddressAsync(...).ConnectionStatus`, com o endereço extraído do instance ID.
  - Funciona mesmo com o áudio indo pelo dongle 2.4G, porque o fone fica pareado por Bluetooth ao mesmo tempo.
  - O Windows guarda o último percentual com o fone desligado, por isso a conexão é obrigatória para haver leitura.
- **Faixa** (`Ui`):
  - `StripForm` é uma janela em camadas (`UpdateLayeredWindow`, alfa por pixel), `TOPMOST`, `NOACTIVATE` e `TOOLWINDOW`.
  - O fundo tem alfa 1, para a faixa inteira continuar clicável.
  - Os glifos são de contorno da fonte `Segoe Fluent Icons`: mouse `U+E962`, fone `U+E7F6`.
  - Um timer de **2 s** acha `Shell_TrayWnd`/`TrayNotifyWnd`, que inclui a seta `^`. Ele reposiciona com `TaskbarGeometry`, reafirma o topo e esconde a faixa em tela cheia (`SHQueryUserNotificationState`).
  - Todo trabalho de UI passa por `SafeUi.Try`, e existe um `ThreadException` handler. Uma exceção nunca pode abrir uma janela de erro por cima de um jogo.
- **Registro de diagnóstico:** `DiagnosticLine.Format` monta uma linha por atualização e `DiagnosticLog` grava em `MonitorBateria.log` ao lado do `.exe`, mantendo só as últimas 24 h, contadas em UTC (corte na 1ª escrita e a cada 60). UTF-8 sem BOM; uma linha cortada por queda do app não gruda na seguinte. Falha de arquivo é ignorada.
- **Desinstalar:** `StripForm` pede confirmação e dispara `UninstallRequested`; `Program` para o timer, desliga o log e chama `Uninstaller.Run` (entrada Run, chave `HKCU\Software\MonitorBateria`, `config.json`, `MonitorBateria.log`). O `.exe` fica, de propósito.

## Restrições que não são óbvias

- **Nunca escrever reports HID no mouse.** Escrever o report `0x10` trava o X11 no bootloader (ver `docs/protocolo-mouse.md`). O app e o `ProtocolProbe` só leem.
- **Windows 11 build 26300 (Insider) bloqueia janelas filhas na barra de tarefas.** Criar uma filha dá `ERROR_ACCESS_DENIED`, e `SetParent` dá erro 87. Por isso a faixa é uma janela topmost sobreposta, e não embutida na barra.
  - O Windows também descarta a barra como dona da janela (`GWLP_HWNDPARENT`).
  - Consequência aceita pelo usuário: a faixa some enquanto um painel do sistema (configurações rápidas, calendário) está aberto e volta em até 2 s depois que o foco vai para outra janela.
  - Não tente de novo essas abordagens sem uma razão nova.
- O SignalRGB (inicia com o Windows) e o `AttackShark.exe` não atrapalham a leitura do mouse; isso foi testado.
- A tela do usuário está em 100% de escala (96 DPI). `StripForm.Render` escala as fontes à mão. Acima de 100% de escala o texto pode sair escalado duas vezes, problema conhecido e ainda não corrigido.
- Para verificar mudanças visuais, capture a região da barra de tarefas (y 1032–1080 nesta tela) com `Graphics.CopyFromScreen` e olhe a imagem. Os testes não cobrem a aparência.
