# VictusPerf

**Criado e desenvolvido por [BG053](https://github.com/BG053).**

Um substituto leve para a aba **Performance Control** do OMEN Gaming Hub, feito para notebooks **HP Victus**.

O OMEN Gaming Hub demora para abrir e deixa vários serviços rodando o tempo todo. O VictusPerf faz só o que importa: troca o modo de desempenho, controla as ventoinhas, mostra temperaturas e limpa a memória RAM. Ele conversa direto com a BIOS e não precisa de nenhum serviço da HP.

![VictusPerf](docs/screenshot.png)

> **Aviso:** projeto pessoal, sem nenhuma ligação com a HP. Ele envia comandos para a BIOS pela mesma interface WMI que o OMEN Gaming Hub usa. Foi testado em um único modelo (veja abaixo). Use por sua conta e risco.

---

## Para quem é

Testado neste notebook:

| | |
|---|---|
| Modelo | HP Victus 15-fa1xxx (placa 8BC8, BIOS F.20) |
| Processador | Intel Core i5-13420H |
| Placa de vídeo | NVIDIA GeForce RTX 3050 6GB Laptop |
| Sistema | Windows 11 |

Deve funcionar em outros HP Victus e OMEN que tenham a classe WMI `hpqBIntM` (a mesma que o OMEN Gaming Hub usa). Os valores enviados para a BIOS, porém, foram ajustados medindo este modelo (veja [O que foi medido](#o-que-foi-medido)). Em outro notebook, confira se o modo Desempenho realmente deixa o processador mais rápido.

## O que tem

### Modos de desempenho
Clique no mostrador ou use as teclas **1**, **2** e **3**.

| Modo | O que faz |
|---|---|
| **Eco** | GPU sem boost e Windows em "Melhor eficiência". Silencioso e poupa bateria. |
| **Equilibrado** | A BIOS segura um pouco o processador. GPU com Dynamic Boost. |
| **Desempenho** | Processador sem freio da BIOS e GPU no TGP máximo, com Dynamic Boost. Para jogos. |

### Ventoinhas e processador
Seletor **Automático / Máximo** (tecla **M**).
- **Máximo** coloca as ventoinhas no limite físico (~5.500 rpm neste modelo) e ajusta o plano de energia do Windows para o processador ficar no turbo: estado mínimo e máximo em 100%, preferência de energia em "desempenho" e boost agressivo.
- **Automático** devolve as ventoinhas para a BIOS e **restaura exatamente** os valores do plano de energia que você tinha antes.
- Com o Máximo ligado na bateria, o app avisa que o notebook vai esquentar e descarregar mais rápido.

### Monitor
- **Processador:** temperatura (cor de frio a quente) e frequência do núcleo mais rápido.
- **Placa de vídeo:** temperatura e consumo em watts, lidos do driver da NVIDIA (NVML).
- **Ventoinhas:** rotação das duas, em rpm.
- **Memória:** quanto está em uso.

### Limpeza de memória RAM
Funciona como o Mem Reduct.
- Botão **Limpar** (tecla **L**): esvazia a memória em uso dos processos, o cache do sistema e a lista de espera de baixa prioridade. Depois mostra quantos MB foram liberados.
- **Limpar a RAM acima de X%:** limpeza automática, **desligada por padrão**. Você escolhe o limite entre 50% e 98% clicando no valor ou girando a rodinha do mouse. Ele confere a cada 15 s e limpa no máximo uma vez a cada 2 minutos.

### Bandeja e inicialização
- Minimizar ou fechar manda o app para a **bandeja**, perto do relógio, e ele some da barra de tarefas. Clique no ícone para abrir. Para sair de verdade, clique com o botão direito no ícone e escolha **Sair**.
- Pelo menu da bandeja dá para trocar de modo sem abrir a janela.
- **Iniciar com o Windows:** cria uma tarefa agendada que abre o app na bandeja ao entrar no Windows e reaplica o último modo. A BIOS também recebe o modo de novo quando o notebook volta da suspensão.
- Abrir o app de novo com ele já rodando só mostra a janela que já existe.

### Atalhos
| Tecla | Ação |
|---|---|
| 1 / 2 / 3 | Eco / Equilibrado / Desempenho |
| M | Liga e desliga o Máximo |
| L | Limpa a RAM |
| Esc | Manda para a bandeja |

Pare o mouse sobre qualquer controle para ver uma dica.

### Linha de comando
```
VictusPerf.exe --apply eco|balanced|performance [--maxfan on|off]
VictusPerf.exe --autostart on|off
VictusPerf.exe --tray
```

## Leve de verdade

| | Consumo medido |
|---|---|
| Na bandeja | ~3 MB de memória (coluna "Memória" do Gerenciador de Tarefas), ~0% de CPU |
| Com a janela aberta | ~0,4% de um núcleo |
| Tamanho | ~65 KB, um único `.exe` |

Isso acontece porque:
- os sensores só são lidos com a janela aberta (a cada 2 s);
- ao ir para a bandeja, os contadores de desempenho são liberados e a memória é devolvida ao Windows;
- nada fica animando sozinho;
- não há serviço do Windows nem processo extra rodando.

## Requisitos
- Windows 10 ou 11, 64 bits.
- .NET Framework 4.8 (já vem no Windows).
- **Permissão de administrador:** a BIOS só aceita comandos de um programa elevado.
- Driver da NVIDIA, para as leituras da GPU (sem ele, aparece "N/D").
- Recomendado: **desinstalar o OMEN Gaming Hub**, para os dois não ficarem brigando pela BIOS.

## Instalação

### Opção 1: baixar pronto
1. Baixe o `.zip` na página de [Releases](../../releases).
2. Extraia em uma pasta fixa, por exemplo `C:\Programas\VictusPerf`.
3. Abra o `VictusPerf.exe` e aceite o pedido de administrador.
4. Ligue **Iniciar com o Windows**, se quiser.

### Opção 2: compilar
Não precisa instalar nada: o compilador C# já vem com o .NET Framework do Windows.
```
build.cmd
```
Isso gera o `VictusPerf.exe` na mesma pasta.

### Atalho sem o pedido de administrador (opcional)
Como o app precisa de administrador, o Windows pede confirmação toda vez que você abre o `.exe`. Para evitar isso, crie uma tarefa agendada com privilégios elevados e aponte o atalho da área de trabalho para ela. Abra um terminal **como administrador** na pasta do app e rode:
```
schtasks /Create /F /TN "VictusPerf-Abrir" /TR "\"%CD%\VictusPerf.exe\"" /SC ONCE /SD 01/01/2000 /ST 00:00 /RL HIGHEST
```
Depois crie um atalho na área de trabalho com o destino:
```
schtasks /run /tn "VictusPerf-Abrir"
```

## Desinstalar
1. Se o **Máximo** estiver ligado, mude para **Automático**. Isso devolve o seu plano de energia original.
2. Desligue **Iniciar com o Windows**. Isso remove a tarefa agendada.
3. Clique com o botão direito no ícone da bandeja e escolha **Sair**.
4. Apague a pasta do app e a pasta `%APPDATA%\VictusPerf`, onde ficam as configurações.
5. Se criou a tarefa do atalho: `schtasks /Delete /F /TN "VictusPerf-Abrir"`.

## O que foi medido

Dois resultados deste modelo contrariam o que parece óbvio:

1. **O modo "Melhor desempenho" do Windows deixava o processador mais lento.** Com carga pesada, o clock médio foi de 2,3 GHz, contra 3,1 GHz no modo "Equilibrado" do Windows. O pico foi de 3,5 GHz, contra 4,5 GHz. Por isso, no modo Desempenho, o app deixa o Windows em "Equilibrado" e quem acelera é a BIOS.
2. **O código "desempenho" da BIOS (0x01) segurava o processador mais do que o código "padrão" (0x00).** Por isso o botão Desempenho envia 0x00 e o Equilibrado envia 0x01. Depois da troca, o Desempenho foi mais rápido em todas as rodadas de teste: o processador passou a puxar 18–20 W, contra 12–16 W.

Também foi testado se dá para passar do Máximo nas ventoinhas: não dá. Pedir 6.000, 7.000 ou 10.000 rpm manualmente continua em ~5.400 rpm, que é o limite físico.

## Como funciona

Tudo passa pela classe WMI `root\wmi : hpqBIntM`, com o comando `0x20008` e a assinatura `SECU`:

| Tipo | Uso |
|---|---|
| `0x1A` | Modo térmico (`[0xFF, modo, 0x01, 0x00]`) |
| `0x22` | Energia da GPU (`[cTGP, Dynamic Boost, 0x01, 0x57]`) |
| `0x27` | Ventoinhas no máximo (liga/desliga) |
| `0x2D` | Leitura das ventoinhas (×100 = rpm) |
| `0x28` | Dados do sistema (versão da política térmica) |

Outras fontes de dados:
- **Temperatura do processador:** zona térmica ACPI, lida pelos contadores de desempenho do Windows.
- **Frequência:** `% Processor Performance` × `Processor Frequency`, por núcleo.
- **Modo de energia do Windows:** `PowerSetActiveOverlayScheme`.
- **Plano de energia:** `PowerWrite{AC,DC}ValueIndex`.
- **Limpeza de RAM:** `NtSetSystemInformation` (`SystemMemoryListInformation`).

Código:
- `VictusPerf.cs`: BIOS, sensores, plano de energia, limpeza de RAM, tarefa agendada e linha de comando.
- `Ui.cs`: a janela, desenhada à mão em WinForms, sem nenhuma biblioteca externa.

## Créditos
Criado e desenvolvido por **[BG053](https://github.com/BG053)**.

Se usar, compartilhar ou fizer uma versão a partir deste projeto, mantenha os créditos ao autor original.

## Licença
[MIT](LICENSE) © 2026 BG053

---

### English summary
A lightweight replacement for the **Performance Control** tab of HP's OMEN Gaming Hub, built for **HP Victus** laptops. It was tested on a Victus 15-fa1xxx (board 8BC8) with an i5-13420H and an RTX 3050.

Features:
- Eco, Balanced and Performance modes;
- max fan mode, which also pins the CPU at turbo and restores your power plan when turned off;
- CPU, GPU, fan and RAM monitor;
- a RAM cleaner like Mem Reduct, with an optional usage threshold;
- tray mode and start with Windows.

It uses about 3 MB of RAM in the tray and talks to the BIOS directly through the `hpqBIntM` WMI interface, without any HP service. It needs admin rights. Not affiliated with HP; use at your own risk.

Created and developed by **[BG053](https://github.com/BG053)**.
