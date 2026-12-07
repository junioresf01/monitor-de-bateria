# Monitor de Bateria

Mostra a bateria do mouse **Attack Shark X11** e do fone **Baseus AeQur GH02** direto na barra de tarefas do Windows, ao lado da seta da bandeja. Assim dá para ver de relance quando é hora de carregar, antes que a bateria acabe no meio do uso.

![Faixa com mouse em 85% e fone em 90% ao lado da seta da bandeja](docs/img/faixa.png)

## Como funciona

| O que aparece | Significa |
|---|---|
| `85%` em branco | nível normal |
| `20%` em vermelho | 20% ou menos: hora de carregar |
| `⚡85%` | carregando (só o mouse, no cabo ou na base) |
| `--` em cinza | sem leitura: aparelho desligado, sem sinal ou Bluetooth desligado |

- As baterias são atualizadas a cada 1 minuto.
- O app inicia junto com o Windows.
- **Botão direito na faixa** abre o menu, com "Iniciar com o Windows" (liga/desliga) e "Sair".
- Não há notificações nem janelas: só a faixa.

## Aparelhos suportados

- **Mouse Attack Shark X11** pelo receptor 2.4G, pelo cabo ou na base de carregamento. O app só **escuta** as mensagens que o mouse envia sozinho e nunca envia comandos a ele.
- **Fone Baseus AeQur GH02** pelo Bluetooth. Funciona mesmo com o som indo pelo dongle 2.4G, desde que o fone também esteja pareado e conectado por Bluetooth. O Bluetooth não informa se o fone está carregando, então ele nunca mostra `⚡`.

O software oficial da Attack Shark e o SignalRGB podem ficar abertos ao mesmo tempo.

## Instalação

Requer Windows 10 ou 11 e o [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).

1. Compile e publique (veja abaixo), ou use uma versão já publicada.
2. Execute `MonitorBateria.exe`. Na primeira execução ele se registra para iniciar com o Windows.

## Compilar

Com o [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) instalado:

```powershell
dotnet test
dotnet publish src/MonitorBateria -c Release -r win-x64 --self-contained false -o publish
.\publish\MonitorBateria.exe
```

Para publicar de novo, feche o app antes (botão direito → Sair): o Windows bloqueia o `.exe` enquanto ele roda.

## Limitações conhecidas

- **A faixa some enquanto um painel do sistema está aberto**, como as configurações rápidas ou o calendário. Ela volta em até 2 segundos depois que você clica em outra janela. Isso acontece porque o Windows coloca a barra de tarefas por cima de tudo nesse momento e não permite que outros apps entrem nela.
- Feito para uma tela em 100% de escala. Com escala maior, o texto pode ficar desproporcional.
- O nome do fone e os códigos do mouse estão fixos no código. Outros modelos precisariam de ajustes.

## Documentação

- [Design](docs/superpowers/specs/2026-12-06-monitor-de-bateria-design.md): objetivos, decisões e alternativas consideradas
- [Protocolo de bateria do mouse](docs/protocolo-mouse.md): como o X11 informa a bateria, levantado com `tools/ProtocolProbe`
