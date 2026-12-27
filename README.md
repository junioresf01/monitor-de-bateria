# Monitor de Bateria

Mostra a bateria do mouse **Attack Shark X11** e do fone **Baseus AeQur GH02** direto na barra de tarefas do Windows, ao lado da seta da bandeja. Assim dá para ver de relance quando é hora de carregar, antes que a bateria acabe no meio do uso.

![Faixa com mouse em 85% e fone em 90% ao lado da seta da bandeja](docs/img/faixa.png)

## Como funciona

| O que aparece | Significa |
|---|---|
| `85%` em branco | nível normal |
| `20%` em vermelho | 20% ou menos (configurável): hora de carregar |
| `⚡85%` | carregando (só o mouse, no cabo ou na base). Durante a carga o mouse repete o número de quando começou a carregar; o valor real aparece ao tirar da carga |
| `85%` em cinza | mouse em repouso (parado ou desligado, com o receptor no PC): último valor lido. No menu: "em repouso". Se ele parou de falar durante a carga, aparece `--` |
| `--` em cinza | sem leitura: aparelho desligado, sem sinal ou Bluetooth desligado |

- As baterias são atualizadas a cada 1 minuto (configurável).
- O app inicia junto com o Windows.
- **Botão direito na faixa** abre o menu. No topo ficam as estimativas de tempo restante; embaixo, "Iniciar com o Windows" (liga/desliga), "Abrir log", "Desinstalar" e "Sair".
- Não há notificações nem janelas: só a faixa.

### Tempo restante

O menu do botão direito mostra quanto tempo a bateria ainda deve durar:

```
Mouse: 64% · ~6 h
Fone: 30% · ~1 h 30 min
──────────────
✓ Iniciar com o Windows
Abrir log
Desinstalar
Sair
```

- A conta usa o ritmo de descarga das últimas ~3 horas de uso. O tempo com o aparelho desligado não conta.
- Acima de 2 horas, o tempo é arredondado para horas inteiras. Abaixo disso, em blocos de 30 minutos.
- `calculando…` aparece depois de uma carga, nos primeiros ~30 minutos de uso ou até a bateria cair 3%.
- `carregando` aparece enquanto o aparelho carrega. Depois de uma carga, a conta recomeça.
- `sem leitura` aparece quando não há leitura da bateria.
- O ritmo de descarga fica guardado no Registro (`HKCU\Software\MonitorBateria`). Ao reiniciar o app ou o PC, se o aparelho não foi carregado nesse meio-tempo, o tempo restante aparece já na primeira leitura, e é refeito quando houver dados novos suficientes.

## Aparelhos suportados

| Aparelho | Situação |
|---|---|
| **Mouse Attack Shark X11** (receptor 2.4G, cabo ou base) | ✅ testado |
| **Fone Baseus AeQur GH02** (Bluetooth) | ✅ testado |
| **Outros mouses Attack Shark** | ⚠️ experimental, **não testado** |

- **Mouse:** o app só **escuta** as mensagens que o mouse envia sozinho e nunca envia comandos a ele.
- **Outros mouses Attack Shark:** mouses da marca que usam o mesmo receptor (código USB `1D57:FA60`) e o mesmo tipo de mensagem de bateria devem funcionar, mas só o X11 foi verificado. Se você usa outro modelo, conte numa [issue](../../issues) se funcionou. Como o app só lê o mouse, não há risco de danificá-lo; no pior caso, a faixa mostra `--`.
- **Fone:** a leitura é pelo Bluetooth e funciona mesmo com o som indo pelo dongle 2.4G, desde que o fone também esteja pareado e conectado por Bluetooth. O Bluetooth não informa se o fone está carregando, então ele nunca mostra `⚡`. Outro fone Bluetooth que informe a bateria ao Windows pode funcionar trocando o nome em `config.json` (não testado).

O software oficial da Attack Shark e o SignalRGB podem ficar abertos ao mesmo tempo.

## Instalação

1. Baixe o `.exe` na página de [Releases](../../releases/latest):
   - **`MonitorBateria-completo.exe`**: roda direto, sem instalar nada (~58 MB);
   - **`MonitorBateria-leve.exe`**: para quem já tem o [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (~26 MB).
2. Coloque o arquivo numa pasta fixa, por exemplo `Documentos\MonitorBateria`, e execute. Na primeira vez ele se registra para iniciar com o Windows e cria o `config.json` na mesma pasta.

O Windows pode mostrar o aviso "O Windows protegeu o computador", porque o executável não tem assinatura digital. Clique em **Mais informações → Executar assim mesmo**.

### Desinstalar

Botão direito na faixa → **Desinstalar**. Depois de confirmar, o app remove a entrada de iniciar com o Windows, os dados dele no Registro (`HKCU\Software\MonitorBateria`), o `config.json` e o `MonitorBateria.log`, e fecha. O `.exe` fica: apague-o você mesmo depois.

### Registro de diagnóstico

O app grava em `MonitorBateria.log`, ao lado do `.exe` (botão direito → **Abrir log**), uma linha por atualização com as mensagens que o mouse enviou e o percentual de cada aparelho. Só as últimas 24 h ficam guardadas (~150 KB com a atualização padrão de 60 s; até ~1 MB com 10 s). Se algo estranho aparecer na faixa, anote a hora e mande esse arquivo numa [issue](../../issues).

## Configuração

O `config.json` fica ao lado do `.exe`. Edite e reinicie o app (botão direito → Sair, depois abra de novo):

```json
{
  "limiteVermelho": 20,
  "atualizarACadaSegundos": 60,
  "fone": "Baseus AeQur GH02",
  "mouse": true
}
```

| Campo | O que faz |
|---|---|
| `limiteVermelho` | a partir de quantos % o aparelho fica vermelho (1 a 99) |
| `atualizarACadaSegundos` | intervalo entre leituras (10 a 3600) |
| `fone` | nome do fone Bluetooth, como aparece no Windows (basta parte do nome); `null` esconde o fone |
| `mouse` | `false` esconde o mouse |

Se o arquivo tiver algum erro, o app usa os valores padrão e não altera o arquivo.

## Compilar

Com o [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) instalado:

```powershell
dotnet test
dotnet publish src/MonitorBateria -c Release -r win-x64 --self-contained false -o publish
.\publish\MonitorBateria.exe
```

Para publicar de novo, feche o app antes (botão direito → Sair): o Windows bloqueia o `.exe` enquanto ele roda.

Novas versões são publicadas automaticamente na aba Releases ao enviar uma tag `v*` (por exemplo `git tag v1.0.1 && git push origin v1.0.1`).

## Limitações conhecidas

- **A faixa some enquanto um painel do sistema está aberto**, como as configurações rápidas ou o calendário. Ela volta em até 2 segundos depois que você clica em outra janela. Isso acontece porque o Windows coloca a barra de tarefas por cima de tudo nesse momento e não permite que outros apps entrem nela.
- Feito para uma tela em 100% de escala. Com escala maior, o texto pode ficar desproporcional.

## Documentação

- [Design](docs/superpowers/specs/2026-12-06-monitor-de-bateria-design.md): objetivos, decisões e alternativas consideradas
- [Protocolo de bateria do mouse](docs/protocolo-mouse.md): como o X11 informa a bateria, levantado com `tools/ProtocolProbe`
