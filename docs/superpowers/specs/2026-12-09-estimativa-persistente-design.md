# Estimativa persistente entre execuções

## Por quê

Ao abrir o app (por exemplo, depois de reiniciar o PC), o menu mostra "calculando…" por pelo menos 30 min, porque o histórico da estimativa fica só em memória. O usuário quer ver logo uma estimativa baseada no que foi aprendido antes, desde que o aparelho não tenha sido carregado nesse meio-tempo.

## Objetivos

- Ao abrir o app, se o aparelho não foi carregado, mostrar a estimativa usando a velocidade de descarga da execução anterior.
- Quando o cálculo novo tiver dados suficientes, ele substitui a estimativa antiga.

## Não-objetivos

- Depois de uma carga, continua "calculando…" (decisão do usuário: a estimativa antiga só aparece se o aparelho não foi carregado).
- Nenhuma marca visual diferenciando estimativa antiga de nova (decisão minha; o usuário pode pedir).

## Abordagens

- **Registro, `HKCU\Software\MonitorBateria` (escolhida).** O app já guarda ali o marcador de primeira execução.
- Arquivo ao lado do `.exe`: falha em pasta protegida e espalha arquivos junto com quem baixa a Release.
- Guardar o tempo restante em vez da velocidade: fica errado se a bateria mudou com o app fechado.

## Desenho

- Por aparelho, guardar a velocidade de descarga (% por hora) e o último percentual lido sem carga.
- A velocidade é gravada sempre que o cálculo normal produz um tempo restante. O último percentual é gravado a cada leitura sem carga.
- Leitura carregando, ou subida de 3% ou mais em relação ao último percentual guardado: a velocidade guardada é apagada.
- Ao abrir: se a primeira leitura não é de carga e não está 3% ou mais acima do último percentual guardado, o estimador usa percentual atual ÷ velocidade guardada enquanto o próprio cálculo diz "calculando…".
- O estimador continua puro (sem acesso ao Registro). A persistência fica atrás de uma interface, para os testes usarem uma versão em memória.
- Falhas de leitura ou escrita no Registro são ignoradas (o app segue como hoje).

## Limitação aceita

Se o aparelho for carregado com o app fechado e depois usado até abaixo do último percentual guardado, a carga não é detectada e aparece a estimativa antiga.

## Fica a critério de quem implementar

Nomes dos valores no Registro, formato da velocidade (ex.: texto invariante), e a forma exata da interface de persistência.
