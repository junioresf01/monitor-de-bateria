# Monitor de Bateria — Design

Data: 2026-12-06

## Intenção (o porquê)

O usuário nunca sabe quando o mouse e o fone sem fio estão descarregando, e às vezes a bateria acaba no meio do uso. Ele quer ver o nível de bateria **sempre visível na barra de tarefas do Windows**, para lembrar de carregar antes de acabar. Não quer notificações: só o visual.

Aparelhos:

- **Mouse Attack Shark X11**: usado pelo receptor 2.4G (USB `VID_1D57 PID_FA60`, aparece como "2.4G Wireless Device").
- **Fone Baseus AeQur GH02**: o áudio vai pelo dongle 2.4G (USB `VID_10D6 PID_4802`, "usb audio game/voice"), mas o fone **também fica conectado por Bluetooth** ao mesmo tempo (endereço `F4:4E:FD:00:01:F8`).

Máquina: Windows 11 Pro, tela em 100% de escala (96 DPI), adaptador Bluetooth Realtek 5.3. Node.js instalado; .NET **não** instalado; sem Python real.

## Objetivos

- Uma faixa à **esquerda da seta da bandeja** (perto do relógio) mostrando símbolo de mouse + `87%` e símbolo de fone + `90%`.
- Quando um aparelho estiver com **20% ou menos**, o símbolo e o número **daquele aparelho** ficam vermelhos.
- Rodar sempre em segundo plano com consumo desprezível (o usuário joga com isso ligado).

## Não-objetivos

- Notificações, toasts, sons ou pop-ups de aviso.
- Tela de configurações, temas, histórico ou gráficos de bateria.
- Suporte a outros mouses ou fones. Modos de conexão cobertos: mouse por receptor 2.4G, por cabo e na base; fone por Bluetooth (com o áudio no dongle). Mouse por Bluetooth e leitura do fone pelo dongle ficam de fora.
- Configurar o mouse (DPI, macros etc.) — isso continua no software da Attack Shark.

## Anti-objetivos (falharia mesmo "funcionando")

- Mostrar um número velho como se fosse atual (ex.: fone desligado e ainda aparecendo 90%).
- Pesar no PC ou causar travadas/atraso no mouse durante jogo.
- Atrapalhar o mouse ou o software oficial da Attack Shark (ex.: travar o receptor).

## Restrições e fatos verificados

- **Fone — bateria via Bluetooth funciona com o áudio no dongle.** O Windows expõe a bateria do perfil Hands-Free na propriedade `{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2` do nó `Baseus AeQur GH02 Hands-Free AG` (lido: 90). A propriedade `... 7` traz o horário da última atualização (atualizou às 23:19 com o áudio pelo dongle). Estado de conexão Bluetooth: `{83DA6326-97A6-4088-9453-A1923F573B29} 15` no nó `BTHENUM\DEV_F44EFD0001F8...` (True). Não há informação de "carregando" por esse caminho.
- **Mouse — protocolo proprietário, ainda desconhecido.** O software oficial (`C:\Program Files (x86)\Attack Shark Software\AttackShark.exe`, usa `hidapi.dll`) procura `VID_1D57`, `PID_FA60` e `PID_FA65` e mostra bateria/carregamento, então a informação passa pelo receptor. As interfaces vendor-defined do receptor estão em `MI_02` (`COL03`/`COL04`, "Dispositivo compatível com HID"). Referência: projeto GitLab "Attack Shark Battery KDE" (Linux, hidraw), que lê bateria de mouses Attack Shark por um canal do fabricante — suporte ao X11 não confirmado.
- Ícones da bandeja têm 16×16 px nessa tela, por isso a opção escolhida é uma faixa própria, não ícones da bandeja.

## Abordagens consideradas

**Visual (escolhido pelo usuário: A)**

- **A — Faixa de texto sobre a barra de tarefas, à esquerda da seta.** Legível, com símbolo + número. É uma janela sem borda posicionada ali, não um ícone oficial. ✅ escolhida.
- B — Dois ícones oficiais da bandeja só com número (símbolo só na dica). Rejeitada: sem símbolo visível.
- C — Ícone oficial com símbolo + número em 16 px. Rejeitada: ilegível.

**Tecnologia (escolhida: C# / .NET)**

- **C# / .NET (WinForms ou WPF).** Acesso nativo a propriedades de dispositivo, HID e Win32 para posicionamento; ~20–40 MB de RAM. Exige instalar o .NET SDK. ✅ escolhida — mais direta para as três partes difíceis, leve o suficiente.
- Electron/Node. Sem instalação nova, mas ~100–150 MB de RAM e >100 MB de disco para mostrar dois números. Rejeitada pelo peso.
- Rust/C++ Win32. Mais leve, mas desenvolvimento bem mais lento, também exige toolchain; ganho imperceptível. Rejeitada.

## Comportamento decidido

Decidido pelo usuário:

- Faixa `[mouse] NN%  [fone] NN%` à esquerda da seta da bandeja.
- **Símbolos de mouse e fone só com contorno**: miolo transparente, contorno branco. Não são emojis coloridos.
- Vermelho por aparelho em **≤ 20%**: o contorno do símbolo e o número daquele aparelho ficam vermelhos.
- Sem notificações.
- **O mouse carrega de dois jeitos**, conforme o momento: **no cabo enquanto está em uso** e **na base quando parado**. O `⚡` e a leitura precisam funcionar nos dois casos.

Decisões de Claude (apresentadas ao usuário, que respondeu "pode seguir" sem objeções):

- Atualização a cada **1 minuto**.
- Aparelho sem leitura (desligado, sem sinal, Bluetooth desconectado, dado velho): mostra `--` em **cinza**.
- Carregando: `⚡` antes do número quando o aparelho informar (o mouse provavelmente informa; o fone via Bluetooth não).
- **Inicia com o Windows.**
- Clique direito na faixa: menu com "Iniciar com o Windows" (liga/desliga) e "Sair". Nada mais.
- Em tela cheia a faixa some junto com a barra e volta depois.
- Conflito com o software da Attack Shark: testar; se os dois disputarem o receptor, pausar a leitura do mouse enquanto `AttackShark.exe` estiver aberto.
- **SignalRGB** inicia com o Windows nesta máquina e costuma falar com receptores HID: testar também e aplicar a mesma regra de pausa se houver conflito.

## Ordem do trabalho

1. **Primeiro, um teste para descobrir o protocolo de bateria do mouse** (ver o que `AttackShark.exe` troca com o receptor e/ou o que o projeto Linux usa) e confirmar leitura a partir de código próprio. Cobrir os três estados de uso real:
   - mouse em uso pelo receptor 2.4G (`PID_FA60`);
   - mouse carregando **no cabo** enquanto é usado — provavelmente vira o modo com fio (`PID_FA65`, também procurado pelo `AttackShark.exe`); confirmar o ID e ler bateria + carregando por esse caminho, com troca a quente entre receptor e cabo;
   - mouse carregando **na base** — descobrir como a base se conecta ao PC e se a leitura (com carregando) continua vindo pelo receptor.
   Se falhar, parar e voltar ao usuário antes de construir o resto — o fallback não foi decidido.
2. Depois: leitura do fone, a faixa, e o restante.

## Deixado para quem construir

- WinForms vs WPF; versão do .NET; framework-dependent vs self-contained (manter o executável pequeno e o consumo baixo).
- Biblioteca HID (ex.: HidSharp) ou P/Invoke direto.
- Técnica de captura do protocolo do mouse (USBPcap/Wireshark, API Monitor, leitura do projeto Linux).
- Como posicionar a faixa (encontrar a área da bandeja via `Shell_TrayWnd`/`TrayNotifyWnd`, reagir a mudanças da barra, multi-monitor: barra principal) e como detectar tela cheia.
- Fonte, tamanho e cores exatas, desde que combinem com a barra escura do Windows 11 e o vermelho seja inconfundível. Origem dos símbolos de contorno (fonte de ícones do Windows, como Segoe Fluent Icons, ou desenho próprio) — *decisão de Claude: preferir contorno de fonte do Windows; desenhar se não houver glifo de mouse/fone só em contorno.*
- Critério de "dado velho" para o fone (ex.: carimbo de horário muito antigo ou Bluetooth desconectado).
- Mecanismo de iniciar com o Windows (chave `Run` do registro ou Agendador de Tarefas).
- Onde guardar o projeto: esta pasta (`monitor de bateria`), que ainda não é um repositório git.
