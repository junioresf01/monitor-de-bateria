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
- O percentual oscila ao sair do carregador (ex.: ⚡88% → 88 → 87 → 86 → 85 em ~1 min).
- **SignalRGB aberto:** leitura normal (não há conflito).
- **Software Attack Shark aberto:** as mensagens continuaram chegando normalmente.

## Exemplos reais

`tests/MonitorBateria.Tests/Fixtures/mouse/`:

- `receiver-ok.hex` — `03 55 40 01 52` (82%, normal)
- `wired-charging.hex` — `03 55 40 03 52` (⚡82%, via FA55)
- `dock-charging.hex` — `03 55 40 03 58` (⚡88%, via FA60 na base)
- `connection-event.hex` — `03 55 40 01 64` (mensagem falsa de conexão)
