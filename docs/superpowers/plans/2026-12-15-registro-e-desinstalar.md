# Registro de diagnóstico e Desinstalar Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Gravar as leituras das últimas 24 h em `MonitorBateria.log` e adicionar "Desinstalar" ao menu.

**Architecture:** A fonte do mouse guarda o rastro cru da última leitura; uma função pura monta a linha; `DiagnosticLog` grava e corta 24 h. `Uninstaller` apaga Run, a chave do app e os arquivos; a `StripForm` pede confirmação e dispara um evento que o `Program` trata.

**Tech Stack:** C#/.NET 10, WinForms, xUnit, Microsoft.Win32.Registry.

**Spec:** `docs/superpowers/specs/2026-12-15-registro-e-desinstalar-design.md`

## Global Constraints

- Arquivo: `MonitorBateria.log` em `AppContext.BaseDirectory` (ao lado do `config.json`).
- Linha: `yyyy-MM-dd HH:mm:ss mouse <rastro> → <leitura> · fone <leitura>`; leitura = texto de `StripPresenter.Present` (`⚡100%`, `80%`, `--`). Aparelho escondido pela configuração: parte omitida.
- Mantém só as últimas 24 h.
- Texto da confirmação, exato: "Remover o início com o Windows, as configurações e o registro do Monitor de Bateria? O arquivo .exe fica; apague-o depois."
- O desinstalar não apaga o `.exe`.
- Nenhuma falha de arquivo/Registro pode lançar exceção para fora nem abrir janela de erro.
- Nunca escrever no mouse. Textos e comentários em português. Repo em CRLF.
- `export PATH="$PATH:/c/Program Files/dotnet"`; encerrar `MonitorBateria` antes de publicar.

## Review Focus

- Pasta sem permissão de escrita / arquivo bloqueado → app segue sem log. Teste: `Log_UnwritablePath_DoesNotThrow`.
- Log com linhas lixo ou de formato antigo → descartadas no corte, sem erro. Teste: `Log_Trim_DropsOldAndGarbage`.
- Desinstalar duas vezes, ou com itens já ausentes → sem exceção. Teste: `Uninstall_MissingItems_DoesNotThrow`.
- Atualização em andamento durante o desinstalar recriando o log → `Program` para o timer e desliga o log antes de apagar (verificação manual descrita na Task 3; o store já engole falhas: teste `Store_SaveAfterKeyDeleted_DoesNotThrow`).
- "Não" na confirmação → nada muda (UI; conferir na revisão que o evento só dispara com "Sim").

---

### Task 1: Rastro do mouse e linha do log

**Files:**
- Modify: `src/MonitorBateria/Devices/Mouse/AttackSharkMouseSource.cs`
- Modify: `src/MonitorBateria/Core/MonitorController.cs`
- Create: `src/MonitorBateria/Core/DiagnosticLine.cs`
- Test: `tests/MonitorBateria.Tests/MouseSourceTests.cs`, `tests/MonitorBateria.Tests/DiagnosticLineTests.cs`, `tests/MonitorBateria.Tests/MonitorControllerTests.cs`

**Interfaces:**
- Produces:
  - `AttackSharkMouseSource.LastTrace : string` — rastro da última `ReadAsync`: para cada PID cujo canal abriu, `"{PID:X4} [{reports}]"` (reports em hex maiúsculo separado por espaço, reports separados por `", "`; timeout não aparece), PIDs separados por `" "`. Nenhum canal abriu → `"não encontrado"`. Inicial: `""`.
  - `MonitorController.LastMouse` / `LastHeadset : BatteryReading?` — leituras cruas da última `RefreshAsync`.
  - `static class DiagnosticLine { static string Format(DateTimeOffset time, string? mouseTrace, BatteryReading? mouse, bool showMouse, BatteryReading? headset, bool showHeadset) }`

- [ ] **Step 1: Write the failing tests**
  - `MouseSourceTests.Trace_ListsRawReports`: canal no receptor com `receiver-ok.hex` duas vezes → `LastTrace == "FA60 [<hex de receiver-ok>, <hex de receiver-ok>]"` (montar o esperado a partir de `Fixture("receiver-ok.hex")` com `Convert.ToHexString` espaçado).
  - `MouseSourceTests.Trace_NoDevice`: todos os PIDs `null` → `"não encontrado"`.
  - `MouseSourceTests.Trace_CableSilentThenReceiver`: cabo abre e dá timeout (fila vazia), receptor responde → começa com `"FA55 [] FA60 ["`.
  - `DiagnosticLineTests.Format_Both`: `Format(new(2026,12,11,19,23,52,TimeSpan.Zero), "FA60 [03 55 40 03 64, 03 55 40 03 64]", new(100,true), true, new(80,false), true)` == `"2026-12-11 19:23:52 mouse FA60 [03 55 40 03 64, 03 55 40 03 64] → ⚡100% · fone 80%"`.
  - `DiagnosticLineTests.Format_NullReadings`: mouse e fone `null`, rastro `"não encontrado"` → `"... mouse não encontrado → -- · fone --"`.
  - `DiagnosticLineTests.Format_HiddenMouse`: `showMouse=false` → `"2026-12-11 19:23:52 fone 80%"`.
  - `MonitorControllerTests.LastReadings_Exposed`: mouse 50%, fone `null` source → `LastMouse == new(50,false)`, `LastHeadset == null`.
- [ ] **Step 2: Run** `dotnet test` — Expected: FAIL (compile).
- [ ] **Step 3: Implement.** A hora no `Format` usa `time.ToString("yyyy-MM-dd HH:mm:ss")` (hora local já vem do relógio). `LastTrace` é montado numa variável local e atribuído no fim da `ReadAsync`.
- [ ] **Step 4: Run** `dotnet test` — Expected: PASS.
- [ ] **Step 5: Commit** `feat: rastro cru do mouse e linha do registro de diagnóstico`

### Task 2: Arquivo de log

**Files:**
- Create: `src/MonitorBateria/Core/DiagnosticLog.cs`
- Modify: `src/MonitorBateria/Program.cs`
- Test: `tests/MonitorBateria.Tests/DiagnosticLogTests.cs`

**Interfaces:**
- Consumes: `DiagnosticLine.Format`, `LastTrace`, `LastMouse`, `LastHeadset` (Task 1).
- Produces: `public sealed class DiagnosticLog(string path, Func<DateTimeOffset>? clock = null) { void Write(string line); void Trim(); bool Enabled { get; set; } = true; }` — `Write` anexa a linha (UTF-8); chama `Trim()` na 1ª escrita e a cada 60. `Trim` regrava o arquivo só com linhas cujos 19 primeiros caracteres são `yyyy-MM-dd HH:mm:ss` (InvariantCulture) e ≥ `clock() - 24 h`. `Enabled=false` faz `Write` não fazer nada. Toda exceção é engolida.

- [ ] **Step 1: Write the failing tests** (pasta temporária por teste, apagada no `Dispose`):
  - `Log_Write_AppendsLines`: duas escritas → arquivo com as duas linhas, em ordem.
  - `Log_Trim_DropsOldAndGarbage`: arquivo pré-escrito com linha de 25 h atrás, linha `"lixo"` e linha de 1 h atrás; relógio fixo; `Trim()` → só a de 1 h atrás.
  - `Log_FirstWrite_Trims`: arquivo com linha de 25 h atrás; `Write(nova)` → só a nova.
  - `Log_UnwritablePath_DoesNotThrow`: caminho numa pasta inexistente dentro de um arquivo (ex.: `Path.Combine(arquivoExistente, "x.log")`) → `Write` e `Trim` não lançam.
  - `Log_Disabled_WritesNothing`: `Enabled=false; Write(..)` → arquivo não existe.
- [ ] **Step 2: Run** `dotnet test --filter DiagnosticLogTests` — Expected: FAIL (compile).
- [ ] **Step 3: Implement** `DiagnosticLog`. No `Program`: guardar a fonte do mouse numa variável (`AttackSharkMouseSource?`), criar `new DiagnosticLog(Path.Combine(AppContext.BaseDirectory, "MonitorBateria.log"))`, e depois de cada `RefreshAsync` escrever `DiagnosticLine.Format(DateTimeOffset.Now, mouseSource?.LastTrace, controller.LastMouse, config.Mouse, controller.LastHeadset, <fone visível>)` dentro de `SafeUi.Try`.
- [ ] **Step 4: Run** `dotnet test` — Expected: PASS.
- [ ] **Step 5: Commit** `feat: registro de diagnóstico das últimas 24 h`

### Task 3: Desinstalar

**Files:**
- Create: `src/MonitorBateria/Startup/Uninstaller.cs`
- Modify: `src/MonitorBateria/Ui/StripForm.cs`, `src/MonitorBateria/Program.cs`
- Modify: `README.md`, `CLAUDE.md`, `.github/release-notes.md` (item 3 do "Como usar")
- Test: `tests/MonitorBateria.Tests/UninstallerTests.cs`, `tests/MonitorBateria.Tests/RegistryEstimateStoreTests.cs`

**Interfaces:**
- Consumes: `StartupRegistration.Disable()`, `DiagnosticLog.Enabled`.
- Produces:
  - `public static class Uninstaller { static void Run(StartupRegistration startup, RegistryKey parent, string appKeyName, IEnumerable<string> files) }` — `startup.Disable()`, `parent.DeleteSubKeyTree(appKeyName, false)`, `File.Delete` de cada arquivo; cada passo em seu próprio try, um falhar não impede os outros.
  - `StripForm.UninstallRequested : EventHandler` — item "Desinstalar" entre "Iniciar com o Windows" e "Sair"; ao clicar, `MessageBox.Show(<texto exato>, "Monitor de Bateria", YesNo, Question)`; dispara o evento só com `Yes`.

- [ ] **Step 1: Write the failing tests** (chave `Software\MonitorBateriaTestsUninstall` com subchaves `Run` e `App`; pasta temporária):
  - `Uninstall_RemovesEverything`: Run com valor `MonitorBateria`, `App` com `FirstRunDone` e `Mouse.UltimoPercentual`, dois arquivos → depois: `startup.IsEnabled == false`, `parent.OpenSubKey("App") == null`, arquivos não existem.
  - `Uninstall_MissingItems_DoesNotThrow`: rodar duas vezes seguidas; e com arquivos inexistentes.
  - `RegistryEstimateStoreTests.Store_SaveAfterKeyDeleted_DoesNotThrow`: apagar a árvore da chave de teste com o store ainda segurando o `RegistryKey`, depois `Save` → não lança.
- [ ] **Step 2: Run** `dotnet test` — Expected: FAIL (compile).
- [ ] **Step 3: Implement** `Uninstaller` e o item na `StripForm`. No `Program`: `form.UninstallRequested` → `timer.Stop()`, `log.Enabled = false`, `Uninstaller.Run(startup, Registry.CurrentUser, @"Software\MonitorBateria", [config.json, MonitorBateria.log])` (caminhos em `AppContext.BaseDirectory`), `Application.Exit()`. Abrir a chave pai para o `DeleteSubKeyTree` como `Registry.CurrentUser.OpenSubKey("Software", writable: true)` e `appKeyName = "MonitorBateria"`.
- [ ] **Step 4: Docs.** README: seção curta "Registro de diagnóstico" (arquivo, 24 h, para que serve) e "Desinstalar" (o que remove, que o `.exe` fica). CLAUDE.md: menu agora tem "Desinstalar"; bullets sobre `DiagnosticLog`/`LastTrace` e `Uninstaller`. release-notes item 3 inclui "Desinstalar".
- [ ] **Step 5: Run** `dotnet test` — Expected: PASS. Publicar (`Stop-Process -Name MonitorBateria`; `dotnet publish src/MonitorBateria -c Release -r win-x64 --self-contained false -o publish`; iniciar), esperar ~1 min e conferir que `publish\MonitorBateria.log` tem uma linha no formato. **Não** clicar em Desinstalar no PC do usuário (apagaria a entrada de iniciar com o Windows); a captura do menu (região da barra, y 1032–1080) só com permissão do usuário.
- [ ] **Step 6: Commit** `feat: opção Desinstalar no menu`
