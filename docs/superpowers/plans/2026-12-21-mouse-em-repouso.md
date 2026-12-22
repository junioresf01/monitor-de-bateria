# Mouse em repouso Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Com o receptor presente e o mouse mudo, mostrar o último valor em cinza em vez de `--`.

**Architecture:** `BatteryReading` ganha `IsStale` (padrão `false`). `AttackSharkMouseSource` devolve o último valor bom com `IsStale = true` quando algum canal abriu e nada veio. `StripPresenter`, `EstimateText.Line`, `MonitorController` e `DiagnosticLine` reagem à marca.

**Tech Stack:** C#/.NET 10, WinForms, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-21-mouse-em-repouso-design.md`

## Global Constraints

- Faixa em repouso: `"{Percent}%"`, `StripColor.Unavailable`, sem `⚡`, mesmo ≤ limiar.
- Menu: `"Mouse: {Percent}% · em repouso"`.
- Log: `→ {Percent}% (repouso)`.
- Estimador recebe `null` para leitura em repouso.
- Nunca escrever no mouse. Português. CRLF.

## Review Focus

- Receptor ausente depois de um valor bom → `--`, não o valor antigo. Teste: `Stale_NotWhenReceiverMissing`.
- Mouse mudo antes de qualquer valor nesta execução → `--`. Teste: `Stale_NoneBeforeFirstReading`.
- Último valor era carregando → em repouso sem `⚡`. Teste: `Present_Stale_NoBoltGray`.
- Valor em repouso ≤ 20% → cinza, não vermelho. Teste: `Present_Stale_LowIsGray`.
- Repouso não alimenta a estimativa (não zera o histórico como "subida", não conta tempo). Teste: `Controller_StaleCountsAsNull`.

---

### Task 1: Leitura em repouso

**Files:**
- Modify: `src/MonitorBateria/Core/BatteryReading.cs`, `src/MonitorBateria/Core/StripPresenter.cs`, `src/MonitorBateria/Core/BatteryEstimator.cs` (`EstimateText.Line`), `src/MonitorBateria/Core/MonitorController.cs`, `src/MonitorBateria/Core/DiagnosticLine.cs`, `src/MonitorBateria/Devices/Mouse/AttackSharkMouseSource.cs`
- Modify: `README.md`, `CLAUDE.md`
- Test: `MouseSourceTests.cs`, `StripPresenterTests.cs`, `BatteryEstimatorTests.cs` (EstimateTextTests), `MonitorControllerTests.cs`, `DiagnosticLineTests.cs`

**Interfaces:**
- Produces: `public sealed record BatteryReading(int Percent, bool IsCharging, bool IsStale = false);`

- [ ] **Step 1: Write the failing tests**
  - `MouseSourceTests.Stale_WhenMouseSilent`: 1ª leitura com receptor `receiver-ok.hex` ×2 → `(82,false)`; 2ª com receptor aberto e mudo (`new FakeChannel()`) → `new BatteryReading(82, false, IsStale: true)`.
  - `MouseSourceTests.Stale_NotWhenReceiverMissing`: 1ª boa; 2ª com todos os PIDs `null` → `null`.
  - `MouseSourceTests.Stale_NoneBeforeFirstReading`: receptor mudo na 1ª leitura → `null`.
  - `MouseSourceTests.Stale_DropsChargingFlag`: 1ª `dock-charging.hex` ×2 (⚡88); 2ª muda → `new(88, false, true)`.
  - `StripPresenterTests.Present_Stale_NoBoltGray`: `Present(new(88, true, true))` → `new DeviceDisplay("88%", StripColor.Unavailable)`.
  - `StripPresenterTests.Present_Stale_LowIsGray`: `Present(new(10, false, true))` → `("10%", Unavailable)`.
  - `EstimateTextTests.Line_Stale`: `Line("Mouse", new(100, false, true), new(EstimateKind.Unavailable))` → `"Mouse: 100% · em repouso"`.
  - `MonitorControllerTests.Controller_StaleCountsAsNull`: fonte devolve 40→30 em 120 min (como `MenuLines_UseInjectedClock`) e depois uma leitura `new(30,false,true)` → `MenuLines == ["Mouse: 30% · em repouso"]`; a seguir `new(30,false)` → linha ainda mostra `~6 h` (a velocidade não foi apagada).
  - `DiagnosticLineTests.Format_Stale`: mouse `new(100,false,true)`, rastro `"FA60 []"` → contém `"mouse FA60 [] → 100% (repouso)"`.
- [ ] **Step 2: Run** `dotnet test` — Expected: FAIL (compile/asserts).
- [ ] **Step 3: Implement.** Fonte: campo `_lastGood` (sem `IsCharging`); quando `trace` não está vazio e o resultado é `null`, devolve `_lastGood with { IsStale = true }`. `MonitorController.Tracked.Line`: leitura em repouso → `Add(null, now)` no estimador; o texto vem de `EstimateText.Line` com a leitura em repouso. `EstimateText.Line`: checa `IsStale` antes do resto.
- [ ] **Step 4: Docs.** README (Como funciona): mouse em repouso mostra o último valor em cinza. CLAUDE.md: bullet do mouse e regra do `StripPresenter`.
- [ ] **Step 5: Run** `dotnet test` — Expected: PASS. Publicar e conferir no log uma linha `(repouso)` quando o mouse dormir (ou registrar que não deu para provocar).
- [ ] **Step 6: Commit** `feat: mouse em repouso mostra o último valor em cinza`
