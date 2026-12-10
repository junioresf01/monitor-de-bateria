# Estimativa persistente Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ao abrir o app, mostrar a estimativa com a velocidade de descarga da execução anterior, se o aparelho não foi carregado.

**Architecture:** `BatteryEstimator` recebe um estado salvo (último percentual sem carga + velocidade em %/h) e expõe o estado atual; continua puro. `MonitorController` carrega/salva esse estado por um `IEstimateStore`. `RegistryEstimateStore` grava em `HKCU\Software\MonitorBateria`.

**Tech Stack:** C#/.NET 10, WinForms, xUnit, Microsoft.Win32.Registry.

**Spec:** `docs/superpowers/specs/2026-12-09-estimativa-persistente-design.md`

## Global Constraints

- Estimativa antiga só aparece se o aparelho não foi carregado: leitura carregando, ou subida de 3% (`BatteryEstimator.MinDrop`) ou mais sobre o último percentual guardado, apaga a velocidade guardada.
- Texto da linha igual ao atual (`EstimateText.Line`), sem marca de "estimativa antiga".
- Falha no Registro nunca derruba o app nem muda o comportamento além de perder a memória.
- Textos e comentários em português. Repo usa CRLF.
- Comandos: `export PATH="$PATH:/c/Program Files/dotnet"`; encerrar `MonitorBateria` antes de publicar.

## Review Focus

- Velocidade salva inválida (0, negativa, NaN, infinita, texto lixo no Registro) → ignorada, mostra "calculando…". Teste: `Saved_InvalidRateIgnored`, `Store_GarbageValues_Ignored`.
- Carga durante a mesma execução, depois de já ter velocidade própria → "calculando…" até nova velocidade. Teste: `ChargeInSession_DropsRate`.
- Primeira leitura nula (aparelho desligado ao abrir) não descarta a velocidade salva. Teste: `Saved_SurvivesNullReading`.
- Subida pequena (< 3%, ruído) mantém a velocidade salva. Teste: `Saved_SmallRiseKept`.
- Aparelho escondido pela configuração (`null` como fonte) não lê nem grava nada no store. Teste: `Store_NotTouchedForHiddenDevice`.

---

### Task 1: Estado salvo no BatteryEstimator

**Files:**
- Modify: `src/MonitorBateria/Core/BatteryEstimator.cs`
- Test: `tests/MonitorBateria.Tests/BatteryEstimatorTests.cs`

**Interfaces:**
- Produces:
  - `public sealed record EstimatorState(int LastPercent, double? PercentPerHour);` (em `BatteryEstimator.cs`)
  - `public BatteryEstimator(EstimatorState? saved = null)`
  - `public EstimatorState? State { get; }` — `null` até haver alguma leitura sem carga (ou estado salvo); `LastPercent` = último percentual sem carga; `PercentPerHour` = velocidade válida mais recente (própria ou salva) ou `null` se apagada.

Regras (substituem a comparação de salto atual, que usa `_samples[^1].Percent`):
- Guardar `_lastPercent` (int?, inicia em `saved?.LastPercent`) e `_rate` (double?, inicia em `saved?.PercentPerHour` só se finito e > 0).
- Leitura carregando → limpa amostras e `_rate = null`.
- Leitura sem carga com `Percent - _lastPercent >= MinDrop` → limpa amostras e `_rate = null`. Depois `_lastPercent = Percent`.
- Quando o cálculo próprio é válido (mesmas condições de hoje: span ≥ `MinActive`, queda ≥ `MinDrop`), `_rate` = velocidade própria.
- `Estimate()`: Unavailable/Charging como hoje; se `_rate` existe → `Remaining = last.Percent / _rate` h; senão Calculating.

- [ ] **Step 1: Write the failing tests** (em `BatteryEstimatorTests.cs`; adicionar o helper `R(int p, bool c = false) => new BatteryReading(p, c)`; os laços de 40→30 em 120 min podem usar o helper existente `Drain(e, T0, 40, 30, 120)`, que devolve o instante final)

```csharp
[Fact] public void Saved_UsedWhileCalculating()
{ var e = new BatteryEstimator(new(30, 5.0)); e.Add(R(30), T0);
  Assert.Equal(new BatteryEstimate(EstimateKind.Remaining, TimeSpan.FromHours(6)), e.Estimate()); }

[Fact] public void Saved_DiscardedAfterJump()
{ var e = new BatteryEstimator(new(30, 5.0)); e.Add(R(33), T0);
  Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind); Assert.Null(e.State!.PercentPerHour); }

[Fact] public void Saved_DiscardedWhenCharging()
{ var e = new BatteryEstimator(new(30, 5.0)); e.Add(R(30, true), T0); e.Add(R(30), T0.AddMinutes(1));
  Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind); }

[Fact] public void Saved_SmallRiseKept()
{ var e = new BatteryEstimator(new(30, 5.0)); e.Add(R(32), T0);
  Assert.Equal(TimeSpan.FromHours(32 / 5.0), e.Estimate().Remaining); }

[Fact] public void Saved_SurvivesNullReading()
{ var e = new BatteryEstimator(new(30, 5.0)); e.Add(null, T0); e.Add(R(30), T0.AddMinutes(1));
  Assert.Equal(TimeSpan.FromHours(6), e.Estimate().Remaining); }

[Theory] [InlineData(0.0)] [InlineData(-2.0)] [InlineData(double.NaN)] [InlineData(double.PositiveInfinity)]
public void Saved_InvalidRateIgnored(double rate)
{ var e = new BatteryEstimator(new(30, rate)); e.Add(R(30), T0);
  Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind); }

[Fact] public void Saved_ReplacedByOwnRate()
{ var e = new BatteryEstimator(new(40, 50.0)); var t = T0;
  for (int i = 0; i <= 120; i++) { e.Add(R(40 - 10 * i / 120), t); t = t.AddMinutes(1); }
  Assert.Equal(TimeSpan.FromHours(6), e.Estimate().Remaining); Assert.Equal(new EstimatorState(30, 5.0), e.State); }

[Fact] public void ChargeInSession_DropsRate()
{ var e = new BatteryEstimator(); var t = T0;
  for (int i = 0; i <= 120; i++) { e.Add(R(40 - 10 * i / 120), t); t = t.AddMinutes(1); }
  e.Add(R(30, true), t); e.Add(R(90), t.AddMinutes(1));
  Assert.Equal(EstimateKind.Calculating, e.Estimate().Kind); Assert.Equal(new EstimatorState(90, null), e.State); }

[Fact] public void State_NullBeforeAnyReading() => Assert.Null(new BatteryEstimator().State);
```

- [ ] **Step 2: Run** `dotnet test --filter BatteryEstimatorTests` — Expected: FAIL (compile: `EstimatorState` not defined).
- [ ] **Step 3: Implement** as regras acima em `BatteryEstimator.cs`. Atualizar o `<summary>` da classe (não é mais "só em memória": aceita estado salvo).
- [ ] **Step 4: Run** `dotnet test` — Expected: todos passam (os testes antigos do estimador também).
- [ ] **Step 5: Commit** `feat: estimador aceita velocidade salva da execução anterior`

### Task 2: RegistryEstimateStore

**Files:**
- Create: `src/MonitorBateria/Core/IEstimateStore.cs`
- Create: `src/MonitorBateria/Startup/RegistryEstimateStore.cs`
- Test: `tests/MonitorBateria.Tests/RegistryEstimateStoreTests.cs`

**Interfaces:**
- Consumes: `EstimatorState` (Task 1).
- Produces:
  - `public interface IEstimateStore { EstimatorState? Load(string device); void Save(string device, EstimatorState state); }`
  - `public sealed class RegistryEstimateStore(RegistryKey key) : IEstimateStore`
  - Valores: `"{device}.UltimoPercentual"` (DWORD) e `"{device}.PorHora"` (string, `CultureInfo.InvariantCulture`, formato `"R"`). `PercentPerHour == null` → apaga `.PorHora`. Load sem `.UltimoPercentual` ou com tipo/percentual (fora de 0–100) inválido → `null`; `.PorHora` ilegível → `PercentPerHour = null`. Toda exceção é engolida (Load → `null`, Save → nada).

- [ ] **Step 1: Write the failing tests** — classe `IDisposable` com chave `Software\MonitorBateriaTests\Estimate` (padrão de `StartupRegistrationTests`; `Dispose` apaga a árvore):
  - `Store_RoundTrip`: `Save("Mouse", new(30, 5.25))` → `Load("Mouse") == new(30, 5.25)`.
  - `Store_NullRate_DeletesValue`: salvar `(30, 5.0)` e depois `(31, null)` → `Load == new(31, null)` e `key.GetValue("Mouse.PorHora")` é `null`.
  - `Store_Missing_ReturnsNull`: `Load("Fone")` → `null`.
  - `Store_GarbageValues_Ignored`: `SetValue("Mouse.UltimoPercentual", "x")` → `Load` `null`; `SetValue("Fone.UltimoPercentual", 40)` + `SetValue("Fone.PorHora", "abc")` → `new(40, null)`.
  - `Store_DevicesIndependent`: salvar Mouse e Fone diferentes, cada `Load` devolve o seu.
- [ ] **Step 2: Run** `dotnet test --filter RegistryEstimateStoreTests` — Expected: FAIL (compile).
- [ ] **Step 3: Implement** as duas classes.
- [ ] **Step 4: Run** `dotnet test` — Expected: PASS.
- [ ] **Step 5: Commit** `feat: guarda a estimativa no Registro`

### Task 3: Controller e Program usam o store; docs

**Files:**
- Modify: `src/MonitorBateria/Core/MonitorController.cs`
- Modify: `src/MonitorBateria/Program.cs:32-35`
- Modify: `README.md` (seção "### Tempo restante"), `CLAUDE.md` (bullet "Estimativa" e nota do Registro em Comandos)
- Test: `tests/MonitorBateria.Tests/MonitorControllerTests.cs`

**Interfaces:**
- Consumes: `IEstimateStore`, `RegistryEstimateStore`, `BatteryEstimator(EstimatorState?)`, `BatteryEstimator.State`.
- Produces: novo parâmetro opcional no fim do construtor: `IEstimateStore? store = null`.

Comportamento: estimadores criados com `store?.Load("Mouse")` / `store?.Load("Fone")` só para fontes não-nulas. Depois de cada `Add`, se `State` não é `null` e mudou desde o último save, `store.Save(nome, State)`. Nomes "Mouse" e "Fone" (os mesmos das linhas do menu). `Program` passa `new RegistryEstimateStore(appKey)`.

- [ ] **Step 1: Write the failing tests** — `FakeStore : IEstimateStore` com `Dictionary<string, EstimatorState>` e contador de `Load`/`Save`:
  - `Store_SavedRateShownOnFirstRefresh`: store com `Mouse = (30, 5.0)`, fonte 30% → `MenuLines == ["Mouse: 30% · ~6 h"]`.
  - `Store_SavesStateAfterRefresh`: store vazio, fonte 50% → `store["Mouse"] == new(50, null)`.
  - `Store_NotTouchedForHiddenDevice`: `new MonitorController(null, src, store: s)` → nenhuma chamada com `"Mouse"`.
  - `Store_SkipsUnchangedState`: duas atualizações com 50% → `Save` chamado 1 vez.
- [ ] **Step 2: Run** `dotnet test --filter MonitorControllerTests` — Expected: FAIL (compile).
- [ ] **Step 3: Implement** controller e `Program`.
- [ ] **Step 4: Docs:** README "Tempo restante": a velocidade fica guardada no Registro; ao abrir, se o aparelho não foi carregado, a estimativa aparece já na primeira leitura; depois de carga, "calculando…". CLAUDE.md: trocar "O histórico fica só em memória" pela regra nova e citar os valores `Mouse.*`/`Fone.*` em `HKCU\Software\MonitorBateria`.
- [ ] **Step 5: Run** `dotnet test` — Expected: PASS. Depois `Stop-Process -Name MonitorBateria`, `dotnet publish src/MonitorBateria -c Release -r win-x64 --self-contained false -o publish`, iniciar `publish\MonitorBateria.exe`, e conferir com `reg query HKCU\Software\MonitorBateria` que aparecem `Mouse.UltimoPercentual`/`Fone.UltimoPercentual`.
- [ ] **Step 6: Commit** `feat: estimativa sobrevive ao reiniciar o app`
