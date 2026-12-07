# Monitor de Bateria — Plano de Implementação

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** App Windows em segundo plano que mostra, numa faixa colada à esquerda da seta da bandeja, a bateria do mouse Attack Shark X11 e do fone Baseus GH02, com contorno/número vermelhos em ≤ 20%.

**Architecture:** WinForms (.NET 10) com uma janela sem borda, transparente e sempre no topo, posicionada sobre a barra de tarefas. Duas fontes de bateria atrás de uma interface comum: mouse via HID (protocolo proprietário descoberto na Tarefa 1) e fone via propriedade de bateria Bluetooth do Windows (WinRT `DeviceInformation`). Um controlador lê as fontes a cada 60 s e um apresentador puro transforma leituras em texto + cor.

**Tech Stack:** C# / .NET 10 (`net10.0-windows10.0.19041.0`), WinForms, HidSharp (NuGet), xUnit, Win32 P/Invoke (`FindWindow`, `GetWindowRect`, `SHQueryUserNotificationState`).

**Spec:** `docs/superpowers/specs/2026-12-06-monitor-de-bateria-design.md`

## Global Constraints

- Limiar vermelho: **≤ 20%** (20 é vermelho, 21 é branco), por aparelho.
- Atualização das baterias: **a cada 60 s** (e uma vez ao iniciar).
- Sem leitura válida → texto `--` em cinza. Nunca mostrar número antigo.
- Carregando → `⚡` antes do número (`⚡87%`).
- Símbolos: **só contorno**, miolo transparente; branco normal, vermelho em baixa, cinza sem leitura. Preferir glifos da fonte `Segoe Fluent Icons` (mouse `U+E962`, fone `U+E7F6`); desenhar à mão só se não forem contorno.
- Cores: normal `#FFFFFF`, baixa `#FF4D4D`, sem leitura `#8A8A8A`.
- Mouse: receptor `VID_1D57 PID_FA60`; cabo provavelmente `PID_FA65` (confirmar na Tarefa 1).
- Fone: propriedade de bateria `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2`; conectado `{83DA6326-97A6-4088-9453-A1923F573B29} 15`; aparelho `Baseus AeQur GH02`.
- Sem notificações, sem tela de configurações. Menu do clique direito: só "Iniciar com o Windows" (marcável) e "Sair".
- Inicia com o Windows via `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, valor `MonitorBateria`, ligado por padrão na primeira execução.
- Consumo desprezível: nenhuma leitura de dispositivo na thread da UI; leitura HID com timeout de **1000 ms**.
- Textos da interface em português.

## Review Focus

1. **Mouse troca entre receptor e cabo no meio do uso** → a leitura continua pelo caminho disponível, com `⚡` no cabo, sem travar nem lançar exceção. Teste: `MouseSourceTests.Read_PrefersWiredThenReceiver` (Tarefa 3).
2. **Receptor plugado mas mouse desligado/dormindo** (sem resposta ou resposta "sem aparelho") → `--` cinza, sem travar a UI. Teste: `MouseSourceTests.Read_ReturnsNull_OnTimeout` e `AttackSharkProtocolTests.Parse_ReturnsNull_WhenNoDevice` (Tarefa 3).
3. **Bluetooth do PC desligado ou fone desligado** → `--` cinza mesmo que o Windows ainda guarde o último percentual. Teste: `HeadsetReadingFactoryTests.Create_ReturnsNull_WhenDisconnected` (Tarefa 4).
4. **Explorer reinicia, barra muda de tamanho/resolução** → a faixa se reposiciona no próximo ciclo da UI. Teste: `TaskbarGeometryTests` + verificação manual reiniciando o Explorer (Tarefa 5).
5. **Valor de bateria absurdo** (>100, <0, nulo, tipo inesperado) → `--`, nunca `255%`. Teste: `StripPresenterTests.Present_TreatsOutOfRangeAsUnavailable` (Tarefa 2) e `HeadsetReadingFactoryTests.Create_ReturnsNull_ForInvalidValues` (Tarefa 4).

---

### Task 1: Preparar ambiente e descobrir o protocolo de bateria do mouse (GATE)

Tarefa de investigação. O resultado é um documento e arquivos de exemplo, não código de produto. **Se não for possível ler a bateria do mouse em qualquer um dos três estados, ou se o SignalRGB impedir a leitura, PARAR e reportar ao usuário. Não seguir para a Tarefa 2.**

**Files:**
- Create: `.gitignore` (`bin/`, `obj/`, `.superpowers/`, `*.user`, `captures/`)
- Create: `MonitorBateria.sln`
- Create: `tools/ProtocolProbe/ProtocolProbe.csproj` (console, `net10.0-windows`, HidSharp)
- Create: `tools/ProtocolProbe/Program.cs`
- Create: `docs/protocolo-mouse.md`
- Create: `tests/MonitorBateria.Tests/Fixtures/mouse/*.hex` (um relatório por arquivo, bytes em hex separados por espaço)

- [ ] **Step 1: Preparar o repositório e o SDK**

Run: `git init` na raiz; criar `.gitignore`; `winget install Microsoft.DotNet.SDK.10`; `dotnet --list-sdks`.
Expected: uma linha `10.0.x`.

- [ ] **Step 2: Escrever o ProtocolProbe**

Comandos: `list` (lista toda interface HID com VID `1D57`: PID, usage page/usage, tamanhos máximos de input/output/feature report e caminho), `send <pid> <usagePage> <hex...>` (envia um output ou feature report e imprime as respostas recebidas em 1000 ms), `listen <pid> <usagePage>` (imprime input reports por 30 s).

- [ ] **Step 3: Levantar o protocolo**

Fontes, nesta ordem: (a) o código do projeto GitLab "Attack Shark Battery KDE" (comando de bateria e layout da resposta); (b) se não servir, capturar com USBPcap + Wireshark o tráfego do `AttackShark.exe` (`C:\Program Files (x86)\Attack Shark Software`) enquanto ele mostra a bateria. Arquivos de captura ficam em `captures/` (fora do git).

- [ ] **Step 4: Confirmar com o ProtocolProbe nos três estados, com `AttackShark.exe` fechado**

1. Mouse em uso pelo receptor (`FA60`).
2. Mouse no cabo, em uso: confirmar o PID com `list` (esperado `FA65`), ler bateria e o indicador de carregando.
3. Mouse na base: descobrir como a base se liga ao PC e se a leitura com carregando vem pelo receptor.
4. Mouse desligado com o receptor plugado: registrar a resposta.

Expected: percentual coerente com o software oficial (±5%) nos estados 1–3, carregando = sim nos estados 2 e 3.

- [ ] **Step 5: Testar conflitos**

Com o SignalRGB aberto (é iniciado com o Windows): o probe ainda lê? A iluminação/configuração do mouse continua funcionando? Repetir com o `AttackShark.exe` aberto. Registrar o resultado. Se o SignalRGB impedir a leitura → GATE (parar e perguntar ao usuário).

- [ ] **Step 6: Documentar e salvar exemplos**

`docs/protocolo-mouse.md`: PID e usage page de cada caminho, tipo de report (output/feature), bytes exatos do pedido, layout da resposta (byte do percentual, byte/bit de carregando, como reconhecer "sem aparelho"), resultado dos conflitos. Salvar respostas reais em `Fixtures/mouse/`: `receiver-ok.hex`, `wired-charging.hex`, `dock-charging.hex`, `receiver-no-device.hex`.

- [ ] **Step 7: Commit**

```bash
git add .gitignore MonitorBateria.sln tools docs tests/MonitorBateria.Tests/Fixtures
git commit -m "chore: probe e documentação do protocolo de bateria do mouse"
```

---

### Task 2: Modelo de leitura e apresentador da faixa

**Files:**
- Create: `src/MonitorBateria/MonitorBateria.csproj` (`WinExe`, `net10.0-windows10.0.19041.0`, `UseWindowsForms`, `Nullable enable`)
- Create: `src/MonitorBateria/Core/BatteryReading.cs`
- Create: `src/MonitorBateria/Core/IBatterySource.cs`
- Create: `src/MonitorBateria/Core/StripPresenter.cs`
- Create: `tests/MonitorBateria.Tests/MonitorBateria.Tests.csproj` (xUnit, referencia o projeto)
- Test: `tests/MonitorBateria.Tests/StripPresenterTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record BatteryReading(int Percent, bool IsCharging);` — `null` (`BatteryReading?`) significa "sem leitura".
  - `public interface IBatterySource { Task<BatteryReading?> ReadAsync(CancellationToken ct); }`
  - `public enum StripColor { Normal, Low, Unavailable }`
  - `public sealed record DeviceDisplay(string Text, StripColor Color);`
  - `public static class StripPresenter { public const int LowThreshold = 20; public static DeviceDisplay Present(BatteryReading? r); }`

- [ ] **Step 1: Escrever os testes**

```csharp
[Theory]
[InlineData(87, false, "87%", StripColor.Normal)]
[InlineData(21, false, "21%", StripColor.Normal)]
[InlineData(20, false, "20%", StripColor.Low)]
[InlineData(5, true, "⚡5%", StripColor.Low)]
[InlineData(87, true, "⚡87%", StripColor.Normal)]
[InlineData(100, false, "100%", StripColor.Normal)]
[InlineData(0, false, "0%", StripColor.Low)]
public void Present_FormatsAndColors(int pct, bool chg, string text, StripColor color)
    => Assert.Equal(new DeviceDisplay(text, color), StripPresenter.Present(new BatteryReading(pct, chg)));

[Fact] public void Present_Null_IsUnavailable()
    => Assert.Equal(new DeviceDisplay("--", StripColor.Unavailable), StripPresenter.Present(null));

[Theory] [InlineData(101)] [InlineData(-1)] [InlineData(255)]
public void Present_TreatsOutOfRangeAsUnavailable(int pct)
    => Assert.Equal(new DeviceDisplay("--", StripColor.Unavailable), StripPresenter.Present(new BatteryReading(pct, false)));
```

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test --filter StripPresenterTests`
Expected: falha de compilação (`StripPresenter` não existe).

- [ ] **Step 3: Implementar os tipos de Interfaces**

- [ ] **Step 4: Rodar e ver passar**

Run: `dotnet test --filter StripPresenterTests`
Expected: todos passam.

- [ ] **Step 5: Commit**

```bash
git add src tests MonitorBateria.sln
git commit -m "feat: modelo de leitura e apresentador da faixa"
```

---

### Task 3: Fonte de bateria do mouse

**Files:**
- Create: `src/MonitorBateria/Devices/Mouse/AttackSharkProtocol.cs`
- Create: `src/MonitorBateria/Devices/Mouse/IHidChannel.cs`
- Create: `src/MonitorBateria/Devices/Mouse/HidSharpChannel.cs`
- Create: `src/MonitorBateria/Devices/Mouse/AttackSharkMouseSource.cs`
- Create: `src/MonitorBateria/Devices/ConflictGuard.cs`
- Test: `tests/MonitorBateria.Tests/AttackSharkProtocolTests.cs`, `MouseSourceTests.cs`, `ConflictGuardTests.cs`

**Interfaces:**
- Consumes: `BatteryReading`, `IBatterySource` (Tarefa 2); `docs/protocolo-mouse.md` e `Fixtures/mouse/*.hex` (Tarefa 1).
- Produces:
  - `public static class AttackSharkProtocol { public const int VendorId = 0x1D57; public const int ReceiverPid = 0xFA60; public const int WiredPid = /* da Tarefa 1 */; public static byte[] BatteryRequest(); public static BatteryReading? ParseBatteryResponse(ReadOnlySpan<byte> report); }`
  - `public interface IHidChannel : IDisposable { /* envia o pedido e devolve a resposta, ou null em 1000 ms */ byte[]? Exchange(byte[] request, TimeSpan timeout); }`
  - `public sealed class AttackSharkMouseSource(Func<int, IHidChannel?> openByPid) : IBatterySource` — `openByPid` devolve `null` se o PID não estiver conectado.
  - `public sealed class ConflictGuard(IReadOnlyCollection<string> processNames, Func<IEnumerable<string>> runningProcessNames) { public bool IsConflicting(); }` — compara nomes sem diferenciar maiúsculas e sem `.exe`.

- [ ] **Step 1: Escrever testes do protocolo usando os exemplos reais**

```csharp
[Fact] public void Parse_ReceiverOk() => Assert.Equal(new BatteryReading(/*% do arquivo*/, false), AttackSharkProtocol.ParseBatteryResponse(Fixture("receiver-ok.hex")));
[Fact] public void Parse_WiredCharging() => Assert.True(AttackSharkProtocol.ParseBatteryResponse(Fixture("wired-charging.hex"))!.IsCharging);
[Fact] public void Parse_DockCharging() => Assert.True(AttackSharkProtocol.ParseBatteryResponse(Fixture("dock-charging.hex"))!.IsCharging);
[Fact] public void Parse_ReturnsNull_WhenNoDevice() => Assert.Null(AttackSharkProtocol.ParseBatteryResponse(Fixture("receiver-no-device.hex")));
[Fact] public void Parse_ReturnsNull_ForShortOrUnrelatedReport() => Assert.Null(AttackSharkProtocol.ParseBatteryResponse(new byte[] { 0x01 }));
```
Os percentuais esperados vêm de `docs/protocolo-mouse.md`. Fixtures copiados para a saída do teste (`CopyToOutputDirectory`).

- [ ] **Step 2: Escrever testes da fonte e do guard**

```csharp
[Fact] public async Task Read_PrefersWiredThenReceiver()
// canal com fio presente e respondendo "wired-charging" → retorna IsCharging=true, e o canal do receptor nunca é aberto
[Fact] public async Task Read_FallsBackToReceiver_WhenWiredAbsent()
// openByPid(WiredPid)=null, receptor responde "receiver-ok" → leitura do receptor
[Fact] public async Task Read_ReturnsNull_OnTimeout()
// canal devolve null → resultado null
[Fact] public async Task Read_ReturnsNull_WhenNothingConnected()
[Fact] public async Task Read_ReturnsNull_WhenChannelThrows()
// Exchange lança IOException → null, sem propagar
[Fact] public void ConflictGuard_DetectsAttackShark()
=> Assert.True(new ConflictGuard(["AttackShark"], () => ["explorer", "attackshark"]).IsConflicting());
[Fact] public void ConflictGuard_FalseWhenAbsent()
=> Assert.False(new ConflictGuard(["AttackShark"], () => ["explorer"]).IsConflicting());
```

- [ ] **Step 3: Rodar e ver falhar**

Run: `dotnet test --filter "AttackSharkProtocolTests|MouseSourceTests|ConflictGuardTests"`
Expected: falha de compilação.

- [ ] **Step 4: Implementar**

`AttackSharkProtocol` segue exatamente `docs/protocolo-mouse.md`. `HidSharpChannel` abre a interface certa (PID + usage page da Tarefa 1) com HidSharp e usa o timeout de leitura. `AttackSharkMouseSource.ReadAsync` roda a troca fora da thread da UI (`Task.Run`), tenta primeiro o cabo e depois o receptor, e sempre fecha o canal.

- [ ] **Step 5: Rodar e ver passar**

Run: `dotnet test`
Expected: todos passam.

- [ ] **Step 6: Verificação real**

Rodar um teste manual temporário (ou o ProtocolProbe usando a classe) nos estados receptor / cabo / base / mouse desligado.
Expected: `87%`, `⚡..%`, `⚡..%`, `null`.

- [ ] **Step 7: Commit**

```bash
git add src tests
git commit -m "feat: leitura de bateria do mouse Attack Shark X11"
```

---

### Task 4: Fonte de bateria do fone (Bluetooth)

**Files:**
- Create: `src/MonitorBateria/Devices/Headset/HeadsetReadingFactory.cs`
- Create: `src/MonitorBateria/Devices/Headset/BluetoothHeadsetSource.cs`
- Test: `tests/MonitorBateria.Tests/HeadsetReadingFactoryTests.cs`

**Interfaces:**
- Consumes: `BatteryReading`, `IBatterySource` (Tarefa 2).
- Produces:
  - `public static class HeadsetReadingFactory { public static BatteryReading? Create(object? batteryProperty, object? connectedProperty); }` — `IsCharging` sempre `false` (o Bluetooth não informa).
  - `public sealed class BluetoothHeadsetSource(string deviceNameContains = "Baseus AeQur GH02") : IBatterySource`

- [ ] **Step 1: Escrever os testes**

```csharp
[Fact] public void Create_ReadsByteValue() => Assert.Equal(new BatteryReading(90, false), HeadsetReadingFactory.Create((byte)90, true));
[Fact] public void Create_ReadsIntValue()  => Assert.Equal(new BatteryReading(18, false), HeadsetReadingFactory.Create(18, true));
[Fact] public void Create_ReturnsNull_WhenDisconnected() => Assert.Null(HeadsetReadingFactory.Create((byte)90, false));
[Fact] public void Create_ReturnsNull_WhenConnectionUnknown() => Assert.Null(HeadsetReadingFactory.Create((byte)90, null));
[Theory] [InlineData(null)] [InlineData("90")] [InlineData(255)] [InlineData(-1)]
public void Create_ReturnsNull_ForInvalidValues(object? v) => Assert.Null(HeadsetReadingFactory.Create(v, true));
```

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test --filter HeadsetReadingFactoryTests`
Expected: falha de compilação.

- [ ] **Step 3: Implementar**

`BluetoothHeadsetSource.ReadAsync`: `DeviceInformation.FindAllAsync` pedindo as duas propriedades das Global Constraints. A bateria vem do nó cujo nome contém `deviceNameContains` e que tem a propriedade de bateria (hoje é o nó "Hands-Free AG"). O conectado vem do nó Bluetooth do aparelho (`System.Devices.Aep.IsConnected`, ou a propriedade `{83DA6326-...} 15` do mesmo container). Repassar para `HeadsetReadingFactory.Create`. Qualquer exceção vira `null`.

- [ ] **Step 4: Rodar e ver passar**

Run: `dotnet test`
Expected: todos passam.

- [ ] **Step 5: Verificação real**

Fone ligado → `90%` (ou o valor atual). Desligar o fone ou o Bluetooth do PC → `null` em até um ciclo.

- [ ] **Step 6: Commit**

```bash
git add src tests
git commit -m "feat: leitura de bateria do fone pelo Bluetooth"
```

---

### Task 5: Faixa na barra de tarefas

**Files:**
- Create: `src/MonitorBateria/Ui/TaskbarGeometry.cs`
- Create: `src/MonitorBateria/Ui/NativeMethods.cs`
- Create: `src/MonitorBateria/Ui/StripForm.cs`
- Test: `tests/MonitorBateria.Tests/TaskbarGeometryTests.cs`

**Interfaces:**
- Consumes: `DeviceDisplay`, `StripColor` (Tarefa 2).
- Produces:
  - `public static class TaskbarGeometry { public const int Gap = 4; public static Rectangle ComputeStripBounds(Rectangle taskbar, Rectangle trayArea, Size strip); }` — borda direita = `trayArea.Left - Gap`, centralizada na vertical dentro de `taskbar`.
  - `public sealed class StripForm : Form { public void Show(DeviceDisplay mouse, DeviceDisplay headset); public event EventHandler? ExitRequested; public event EventHandler<bool>? StartupToggled; public bool StartupChecked { get; set; } }`

- [ ] **Step 1: Escrever os testes de geometria**

```csharp
[Fact] public void Bounds_EndJustLeftOfTray()
{
    var r = TaskbarGeometry.ComputeStripBounds(new(0, 1032, 1920, 48), new(1700, 1032, 220, 48), new(120, 24));
    Assert.Equal(new Rectangle(1700 - 4 - 120, 1032 + 12, 120, 24), r);
}
[Fact] public void Bounds_FollowTaskbarHeightChange()
{
    var r = TaskbarGeometry.ComputeStripBounds(new(0, 1008, 1920, 72), new(1700, 1008, 220, 72), new(120, 24));
    Assert.Equal(1008 + 24, r.Y);
}
```

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test --filter TaskbarGeometryTests`
Expected: falha de compilação.

- [ ] **Step 3: Implementar `TaskbarGeometry` e rodar os testes**

Run: `dotnet test --filter TaskbarGeometryTests`
Expected: passam.

- [ ] **Step 4: Implementar `StripForm` e `NativeMethods`**

- Janela sem borda, `TopMost`, fora do Alt+Tab (`WS_EX_TOOLWINDOW`), fundo transparente com texto anti-aliased (layered window, `UpdateLayeredWindow` com alfa por pixel, para não ficar com borda serrilhada sobre a barra escura).
- Desenha, da esquerda para a direita: glifo do mouse, texto do mouse, espaço, glifo do fone, texto do fone. Fonte `Segoe UI Semibold` 9pt para o texto e `Segoe Fluent Icons` para os glifos. Cor de glifo e texto pela `StripColor` (Global Constraints). A largura acompanha o conteúdo.
- Área da bandeja: `FindWindow("Shell_TrayWnd")` → filho `TrayNotifyWnd`. Verificar nesta máquina, com captura de tela, se o retângulo começa na seta `^`. Se não começar, usar o filho que contém a seta. Se não achar nada, a faixa fica invisível (não chuta posição).
- Timer da UI de **2 s**: recalcula a posição, reafirma `TopMost` e esconde a faixa quando `SHQueryUserNotificationState` retornar `QUNS_BUSY`, `QUNS_RUNNING_D3D_FULL_SCREEN` ou `QUNS_PRESENTATION_MODE`.
- Clique direito: `ContextMenuStrip` com "Iniciar com o Windows" (marcável → `StartupToggled`) e "Sair" (→ `ExitRequested`).

- [ ] **Step 5: Verificação manual (com dados falsos fixos 87% / ⚡18%)**

Conferir com captura de tela:
- (a) a faixa está colada à esquerda da seta;
- (b) o fone aparece em vermelho, contorno e número;
- (c) não há borda nem fundo visível;
- (d) a faixa reaparece no lugar ao reiniciar o Explorer (`Stop-Process -Name explorer`) e ao mudar a resolução;
- (e) some num jogo ou vídeo em tela cheia e volta depois.

- [ ] **Step 6: Commit**

```bash
git add src tests
git commit -m "feat: faixa de bateria sobre a barra de tarefas"
```

---

### Task 6: Ligar tudo, iniciar com o Windows e publicar

**Files:**
- Create: `src/MonitorBateria/Core/MonitorController.cs`
- Create: `src/MonitorBateria/Startup/StartupRegistration.cs`
- Create: `src/MonitorBateria/Program.cs`
- Test: `tests/MonitorBateria.Tests/MonitorControllerTests.cs`, `StartupRegistrationTests.cs`

**Interfaces:**
- Consumes: `IBatterySource`, `StripPresenter`, `DeviceDisplay` (Tarefa 2); `AttackSharkMouseSource`, `ConflictGuard` (Tarefa 3); `BluetoothHeadsetSource` (Tarefa 4); `StripForm` (Tarefa 5).
- Produces:
  - `public sealed class MonitorController(IBatterySource mouse, IBatterySource headset, ConflictGuard mouseGuard) { public Task<(DeviceDisplay Mouse, DeviceDisplay Headset)> RefreshAsync(CancellationToken ct); }`
  - `public sealed class StartupRegistration(RegistryKey runKey, string valueName, string exePath) { public bool IsEnabled { get; } public void Enable(); public void Disable(); }`

- [ ] **Step 1: Escrever os testes**

```csharp
[Fact] public async Task Refresh_PresentsBoth()
// fontes falsas: mouse 87%/false, fone 18%/false → ("87%", Normal), ("18%", Low)
[Fact] public async Task Refresh_MouseUnavailable_WhenConflicting()
// guard retorna true → mouse ("--", Unavailable) e a fonte do mouse NÃO é chamada; fone continua normal
[Fact] public async Task Refresh_SourceThrows_IsUnavailable()
// fonte do fone lança → fone ("--", Unavailable), mouse não é afetado
[Fact] public void Startup_EnableDisable_RoundTrip()
// RegistryKey de teste em HKCU\Software\MonitorBateriaTests\Run (apagada no Dispose):
// Enable → IsEnabled true e o valor é "\"<exePath>\""; Disable → IsEnabled false
```

- [ ] **Step 2: Rodar e ver falhar**

Run: `dotnet test --filter "MonitorControllerTests|StartupRegistrationTests"`
Expected: falha de compilação.

- [ ] **Step 3: Implementar `MonitorController` e `StartupRegistration`**

O controlador lê as duas fontes em paralelo. Exceção em uma não afeta a outra.

- [ ] **Step 4: Rodar e ver passar**

Run: `dotnet test`
Expected: todos passam.

- [ ] **Step 5: Implementar `Program.cs`**

- Instância única por `Mutex` nomeado `MonitorBateria.SingleInstance`.
- Na primeira execução, ativa o início com o Windows. Para isso grava o marcador `FirstRunDone` em `HKCU\Software\MonitorBateria`.
- `ConflictGuard` com `["AttackShark"]`, mais `"SignalRgb"` se a Tarefa 1 registrou conflito com ele.
- `System.Windows.Forms.Timer` de 60 s mais uma leitura imediata ao iniciar chamam `RefreshAsync` e repassam o resultado a `StripForm.Show`.
- O evento `ExitRequested` encerra o app.

- [ ] **Step 6: Publicar e medir**

Run: `dotnet publish src/MonitorBateria -c Release -r win-x64 --self-contained false -o publish`
Rodar `publish\MonitorBateria.exe` por 10 minutos e medir com o Gerenciador de Tarefas.
Expected: memória abaixo de 60 MB e CPU em 0% quando ocioso.

Conferir também:
- o valor `MonitorBateria` aparece em `HKCU\...\Run`;
- desmarcar "Iniciar com o Windows" no menu remove esse valor;
- depois de reiniciar o Windows, a faixa aparece sozinha.

- [ ] **Step 7: Verificação de ponta a ponta**

- O mouse sai do receptor para o cabo e o `⚡` aparece em até 60 s.
- O mouse vai para a base e mostra `⚡`.
- O fone desligado vira `--` cinza.
- Abrir o `AttackShark.exe` deixa o mouse em `--`. Fechar volta a mostrar o número.

- [ ] **Step 8: Commit**

```bash
git add src tests
git commit -m "feat: app completo com atualização, início automático e menu"
```
