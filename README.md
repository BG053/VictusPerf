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
| **Eco** | Processador sem turbo (~1,9 GHz), GPU a 60 W e Windows em "Melhor eficiência". Silencioso e poupa bateria. |
| **Equilibrado** | Processador limitado a 3,4 GHz, GPU a 65 W (Dynamic Boost). Menos calor e barulho. |
| **Desempenho** | Processador com turbo total (até 4,6 GHz) e GPU no TGP máximo (75 W). Para jogos. |

Medido com os 12 núcleos em carga total, na tomada:

| Modo | Núcleo mais rápido | Clock médio | Limite da GPU |
|---|---|---|---|
| Eco | 1,9 GHz | 1,8 GHz | 60 W |
| Equilibrado | 2,9–3,2 GHz | 2,2–2,5 GHz | 65 W |
| Desempenho | 3,9–4,0 GHz | 2,6–2,9 GHz | 75 W |

Medido do mesmo jeito, **na bateria**:

| Modo | Núcleo mais rápido | Clock médio |
|---|---|---|
| Eco | 1,8 GHz | 1,4 GHz |
| Equilibrado | 2,1–2,5 GHz | 1,8–2,2 GHz |
| Desempenho | 4,1 GHz | 3,5 GHz |

Antes da v1.3.2, o plano de energia que veio no notebook travava a bateria em ~0,8 GHz. Ele limitava os núcleos de desempenho a 40%, desligava o turbo, deixava a maioria dos núcleos "dormindo" e usava resfriamento passivo.

O processador é ajustado pelo plano de energia ativo do Windows:
- preferência de energia (EPP) dos dois tipos de núcleo;
- turbo e política de aceleração;
- teto de frequência;
- núcleos acordados;
- resfriamento: ativo no Desempenho e no Equilibrado, passivo no Eco.

O modo escolhido vale **igual na tomada e na bateria**. Ao ligar ou desligar o carregador, o app reaplica o modo, porque o Windows guarda alguns ajustes separados para cada situação. Para poupar bateria, use o Eco ou ligue "Modo Eco na bateria" na Automação. Os valores originais do plano ficam guardados e voltam quando você desinstala.

### Ventoinhas e processador
Seletor **Automático / Máximo** (tecla **M**).
- **Máximo** coloca as ventoinhas no limite físico (~5.500 rpm neste modelo) e mantém o processador sempre com clock alto (estado mínimo em 100%), sem ultrapassar o limite do modo escolhido.
- **Automático** devolve as ventoinhas para a BIOS e deixa o processador baixar o clock quando está parado.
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

### Automação
Abra pela **engrenagem** na barra de título ou por **Automação…** no menu da bandeja. Tudo vem desligado; você liga só o que quiser.

- **Perfil de jogos:** cadastre os jogos escolhendo um programa aberto da lista ou procurando o `.exe`. Quando um deles abre, o app liga **Desempenho com ventoinhas no máximo**. Quando o jogo fecha, volta ao modo que você usava antes.
- **Bateria:** ao tirar da tomada, vai para **Eco**. Ao ligar de novo, volta ao seu modo.
- Se você mudar o modo na mão enquanto uma regra está valendo, a sua escolha vence até a regra acabar.
- Quando uma regra liga sozinha, o painel mostra "Ligado sozinho: jogo aberto" (ou "notebook na bateria"). Com o app na bandeja, aparece uma notificação.
- A verificação roda a cada 5 s e **só existe se alguma regra estiver ligada**. Sem regras, não gasta nada.

### Atalhos
Dentro da janela:

| Tecla | Ação |
|---|---|
| 1 / 2 / 3 | Eco / Equilibrado / Desempenho |
| M | Liga e desliga o Máximo |
| L | Limpa a RAM |
| Esc | Manda para a bandeja |

**Atalhos globais**, que funcionam com o app na bandeja e dentro dos jogos (dá para desligar na janela de Automação):

| Tecla | Ação |
|---|---|
| Ctrl+Alt+P | Passa para o próximo modo (Eco → Equilibrado → Desempenho) |
| Ctrl+Alt+F | Liga e desliga o Máximo (ventoinhas) |

Se outro programa já usar uma dessas combinações, a janela de Automação avisa qual é.

**Tecla OMEN do teclado:** abre o painel. Com o painel aberto na frente, apertar de novo manda ele para a bandeja. A tecla chega como um evento da BIOS (`hpqBEvnt`, ID 29, dado `0x21A5`), que o app escuta sem consultar nada em intervalos, então não gasta processador. Em modelos que não mandam esse evento, a tecla simplesmente não faz nada.

Pare o mouse sobre qualquer controle para ver uma dica.

### Linha de comando
```
VictusPerf.exe --apply eco|balanced|performance [--maxfan on|off]
VictusPerf.exe --autostart on|off
VictusPerf.exe --tray
VictusPerf.exe --install      (cria a tarefa que abre sem o aviso de administrador)
VictusPerf.exe --cleanup      (usado pelo desinstalador)
```

## Leve de verdade

| | Consumo medido |
|---|---|
| Na bandeja | ~3 MB de memória (coluna "Memória" do Gerenciador de Tarefas), ~0% de CPU |
| Com a janela aberta | ~0,4% de um núcleo |
| Tamanho | ~70 KB, um único `.exe` |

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

Na página de [Releases](../../releases/latest) há dois arquivos. Escolha um:

| Arquivo | Para quem |
|---|---|
| **`VictusPerf-Setup-X.Y.Z.exe`** (recomendado) | Instala em *Arquivos de Programas*, cria atalhos no menu Iniciar e na área de trabalho que **abrem sem o aviso de administrador**, oferece iniciar com o Windows e aparece em *Configurações > Aplicativos* para desinstalar. **Atualiza com um clique** dentro do app. |
| **`VictusPerf-X.Y.Z.exe`** | O app solto, sem instalar. Coloque numa pasta fixa e abra (pede administrador toda vez). |

O Windows SmartScreen pode avisar que o app é de "editor desconhecido", porque o executável não tem assinatura digital paga. Clique em **Mais informações > Executar assim mesmo**. O código-fonte está todo aqui para quem quiser conferir ou compilar.

### Compilar você mesmo
Não precisa instalar nada: o compilador C# já vem com o .NET Framework do Windows.
```
build.cmd
```
Para gerar o instalador, use o [Inno Setup 6](https://jrsoftware.org/isinfo.php): `ISCC.exe installer\VictusPerf.iss`.

### Usando o `.exe` solto e quer abrir sem o aviso de administrador?
Rode uma vez `VictusPerf.exe --install`, aceitando o pedido de administrador. Isso cria a tarefa agendada `VictusPerf-Abrir`. Depois faça um atalho na área de trabalho com o destino:
```
schtasks /run /tn "VictusPerf-Abrir"
```

## Atualizações
Ao abrir o painel, o app confere no GitHub se saiu uma versão nova. Isso acontece uma vez por abertura, e nunca enquanto ele está só na bandeja. Se houver uma, aparece **"Nova versão X.Y.Z"** ao lado do título:
- **Instalado pelo setup:** um clique baixa o instalador novo, atualiza e reabre o app, mantendo as suas configurações.
- **`.exe` solto:** o clique abre a página de download.

Também dá para conferir pelo menu da bandeja, em **Procurar atualização**.

## Desinstalar
**Instalado pelo setup:** vá em *Configurações > Aplicativos > VictusPerf > Desinstalar*. O desinstalador:
- fecha o app;
- devolve o seu plano de energia original;
- solta as ventoinhas;
- remove as tarefas agendadas;
- apaga as configurações.

**`.exe` solto:**
1. Se o **Máximo** estiver ligado, mude para **Automático**. Isso devolve o seu plano de energia original.
2. Desligue **Iniciar com o Windows**.
3. Clique com o botão direito no ícone da bandeja e escolha **Sair**.
4. Apague a pasta do app e a pasta `%APPDATA%\VictusPerf`.
5. Se criou a tarefa do atalho: `schtasks /Delete /F /TN "VictusPerf-Abrir"`.

## Para quem mantém o projeto: lançar uma versão nova
É tudo automático pelo GitHub Actions (`.github/workflows/release.yml`):
```
git add -A
git commit -m "o que mudou"
git push
git tag v1.2.0
git push origin v1.2.0
```
Em poucos minutos o GitHub:
1. compila o `.exe` com a versão da tag;
2. gera o instalador;
3. cria a Release com os dois arquivos.

Quem usa o app vê o aviso de atualização na próxima vez que abrir o painel. Commits sem tag só atualizam o código, sem lançar versão.

## O que foi medido

Alguns resultados deste modelo contrariam o que parece óbvio:

1. **O modo "Melhor desempenho" do Windows deixava o processador mais lento.** Com carga pesada, o clock médio foi de 2,3 GHz, contra 3,1 GHz no modo "Equilibrado" do Windows. O pico foi de 3,5 GHz, contra 4,5 GHz. Por isso, no modo Desempenho, o app deixa o Windows em "Equilibrado".
2. **O código "desempenho" da BIOS (0x01) segurava o processador mais do que o código "padrão" (0x00).** Por isso o Desempenho envia 0x00 e o Equilibrado envia 0x01.
3. **Os modos da BIOS quase não mudam o processador.** O comando de limite de potência que o OMEN usa (`0x29`, PL1/PL2) não teve efeito medível. A diferença entre os modos vem do plano de energia do Windows (turbo, EPP e teto de frequência), que tem efeito claro e previsível.
4. **Testes de carga em segundo plano enganam.** O Windows 11 freia processos sem janela (EcoQoS) e os joga nos núcleos econômicos. Os números acima foram medidos com esse freio desligado para o teste, como acontece com um jogo em primeiro plano.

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
- `Ui.cs`: a janela, desenhada à mão em WinForms, sem nenhuma biblioteca externa, e a busca por atualizações.
- `Version.cs`: número da versão (o GitHub Actions preenche a partir da tag).
- `installer/VictusPerf.iss`: script do instalador (Inno Setup).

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
