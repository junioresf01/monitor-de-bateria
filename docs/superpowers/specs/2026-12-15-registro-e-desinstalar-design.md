# Registro de diagnóstico e Desinstalar

## Por quê

- **Registro:** hoje, para entender um comportamento estranho (o 100% falso ao pôr o mouse na base, o fone em `--`), é preciso escutar o aparelho ao vivo. Com um arquivo das últimas leituras, o usuário só diz quando aconteceu.
- **Desinstalar:** apagar o `.exe` deixa para trás a entrada de iniciar com o Windows, o Registro do app e o `config.json`.

## Objetivos

- `MonitorBateria.log` ao lado do `.exe` (mesmo lugar do `config.json`), uma linha por atualização, com as mensagens cruas do mouse lidas naquela atualização, o resultado do mouse e o do fone. Exemplo:
  `2026-12-11 19:23:52 mouse FA60 [03 55 40 03 64, 03 55 40 03 64] → ⚡100% · fone 80%`
- Guarda só as últimas 24 h (~150 KB), apagando linhas antigas sozinho.
- Item "Desinstalar" no menu, acima de "Sair". Pede confirmação: "Remover o início com o Windows, as configurações e o registro do Monitor de Bateria? O arquivo .exe fica; apague-o depois." Se sim: remove a entrada Run, a chave `HKCU\Software\MonitorBateria` inteira, o `config.json` e o `MonitorBateria.log`, e fecha o app.

## Não-objetivos

- O desinstalar **não** apaga o `.exe` (decisão do usuário: no PC dele o `.exe` fica na pasta `publish` do projeto).
- Sem opção para ligar/desligar o registro, sem notificações.

## Restrições

- Falha ao gravar o registro nunca afeta o app (nada de janela de erro; ver `SafeUi`).
- Continua só lendo o mouse; registrar não muda o protocolo.
- Textos em português.

## Abordagens

- **Arquivo ao lado do `.exe` (escolhida):** fácil de achar e enviar; o `config.json` já fica ali.
- `%LOCALAPPDATA%`: mais "correto" no Windows, mas difícil de achar.
- Visualizador de eventos do Windows: exige registrar fonte como administrador.

## Desenho (decisões minhas)

- A fonte do mouse expõe as mensagens cruas da última leitura (PID + bytes em hex); o fone só registra o resultado (percentual ou `--`).
- A linha é montada por uma função pura (testável); a gravação e o corte de 24 h ficam numa classe de arquivo, testada com pasta temporária. O corte roda ao abrir e a cada ~60 linhas.
- O desinstalar fica numa classe testada com chave de Registro e pasta de teste; a confirmação é uma `MessageBox` Sim/Não, só aberta por clique do usuário.

## Fica a critério de quem implementar

Nomes de classes, formato exato do hex, onde o corte de 24 h é disparado.
