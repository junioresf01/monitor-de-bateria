# Protocolo de bateria — Attack Shark X11

Levantado em 2026-12-07 com `tools/ProtocolProbe` (somente leitura) e a biblioteca
[attack-shark-x11-driver](https://github.com/HarukaYamamoto0/attack-shark-x11-driver) (MIT).

> **Nunca escrever reports no mouse.** Segundo essa biblioteca, qualquer escrita no report `0x10`
> coloca o X11 no bootloader e o deixa preso lá. O app só lê.

## Caminhos

| Estado | VID:PID | Interface | Observação |
|---|---|---|---|
| Em uso pelo receptor 2.4G | `1D57:FA60` | MI_02, coleção com usage page `0x0A` (COL03), input report de 5 bytes | |
| Carregando na **base** | `1D57:FA60` | igual ao receptor | a base fica no USB do PC e o receptor espetado nela |
| Carregando no **cabo** (em uso) | `1D57:FA55` | MI_02, usage page `0x0A`, 5 bytes | enquanto o cabo está ligado, o receptor `FA60` fica mudo |

O `AttackShark.exe` também procura `PID_FA65`, mas isso não apareceu com o X11. Esse PID é ignorado.

## Mensagem de bateria (passiva — não há pedido)

O mouse manda sozinho, a cada ~2 s (às vezes 4 s), um input report de 5 bytes:

| Byte | Valor | Significado |
|---|---|---|
| 0 | `0x03` | report ID |
| 1 | `0x55` | código do modelo X11 |
| 2 | `0x40` (ou `0x41`) | tipo: bateria |
| 3 | `0x01` normal, `0x02` carga completa, `0x03` carregando | estado |
| 4 | `0x00`–`0x64` | percentual (sem escala) |

Carregando = estado `0x02` ou `0x03`.

## Comportamentos observados

- **Mouse desligado:** nenhuma mensagem (57 s de silêncio).
- **Ao conectar ou desconectar** (ligar, desligar, sair do cabo para a base) chega **uma** mensagem solta
  `03 55 40 01 64`, que diz "100% normal" e é falsa. Logo depois vem o valor real.
  **Regra:** só aceitar uma leitura quando a mesma mensagem chegar **duas vezes seguidas**.
- **Durante a carga, o percentual congela** no valor da hora em que a carga começou, **no cabo e na base**.
  O mouse continua mandando mensagens com estado "carregando", mas sempre com o mesmo número; o valor real
  só aparece quando ele sai da carga. Com o cabo ligado o receptor fica mudo, então não há outra fonte.
  Exemplos do `MonitorBateria.log` (2026-12-19):
  - cabo: `13%` → ⚡13% por 5 min → tirado: `46%`;
  - base: `55%` → ⚡54% por 6 min → tirado: `57%`.

  A velocidade de carga varia muito (de ~0,5% a ~6% por minuto nessas medições), por isso o app não tenta
  estimar o valor durante a carga: mostra o número que o mouse envia (decisão do usuário).
- O percentual oscila ao sair do carregador (ex.: ⚡88% → 88 → 87 → 86 → 85 em ~1 min).
- **Mensagem de tipo desconhecido:** `03 55 F9 FF 0A` (byte 2 = `0xF9`) apareceu uma vez, misturada às de
  bateria (2026-12-15 16:28). Significado desconhecido; o app ignora tudo que não tem `0x40`/`0x41` no byte 2.
- **SignalRGB aberto:** leitura normal (não há conflito).
- **Software Attack Shark aberto:** as mensagens continuaram chegando normalmente.

## Exemplos reais

`tests/MonitorBateria.Tests/Fixtures/mouse/`:

- `receiver-ok.hex` — `03 55 40 01 52` (82%, normal)
- `wired-charging.hex` — `03 55 40 03 52` (⚡82%, via FA55)
- `dock-charging.hex` — `03 55 40 03 58` (⚡88%, via FA60 na base)
- `connection-event.hex` — `03 55 40 01 64` (mensagem falsa de conexão)
