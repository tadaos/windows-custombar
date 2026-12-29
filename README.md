# TadaoBar

Barra para Windows em C# e WPF com dock, launcher (Alt + Espaço), organização de janelas, monitor de hardware, controles de áudio, perfis automáticos e acompanhamento de projetos e agentes de IA.

## Compilar e executar

Use Windows x64 com o compilador do .NET Framework 4.x, WPF e o Windows SDK 10.0.26100.0 nos caminhos padrão. Encerre a barra antes de recompilar na mesma pasta. Execute na raiz pelo PowerShell.

```powershell
.\build.cmd
if ($LASTEXITCODE -eq 0) { .\TadaoBar.exe }
```

Mantenha a pasta `Fonts` junto do executável. A barra grava preferências na própria pasta, que precisa permitir escrita.

## Iluminação RGB

No botão **RGB**, selecione **Fixa**, **Tema** ou **Wallpaper**, marque os grupos, ajuste a intensidade e clique em **Aplicar**. Em **Fixa**, arraste na faixa para escolher o matiz e no quadro para ajustar a saturação e o brilho. As setas fazem ajustes finos e Shift + setas muda o matiz. Os oito atalhos coloridos usam saturação máxima. O nono seleciona branco. O **Reforço de saturação** de Tema e Wallpaper é salvo separadamente. Em 0% mantém a cor original e em 100% leva a saturação ao máximo, preservando tons quase neutros. Ajuste a intensidade à parte. O modo Wallpaper usa a mesma amostra de cinco segundos do tema dinâmico, mesmo com a barra em cor fixa. A captura pausa em vídeo e no modo de economia. **Pausar** mantém a última cor. **Apagar** envia preto e **Arco-íris** reaplica os efeitos predefinidos, sem recuperar a fase anterior da animação. A barra salva as preferências em `central.json` e inicia sem enviar cores.

- Fans e AK620 compartilham o JRAINBOW1 da MAG B560M BAZOOKA. O acesso USB verifica o dispositivo 1462:7D18 e o relatório de 185 bytes antes de enviar ajustes voláteis.
- GPU e RAM usam o serviço OpenRGB 1.1 local em `127.0.0.1:6742` com PawnIO. Mantenha apenas os detectores HyperX DRAM, Kingston Fury DDR4 DRAM e MSI GeForce RTX 4070 Gaming X Trio. O DuoCast deve ficar excluído porque a detecção provoca piscadas. Se o serviço estiver parado, use **Iniciar serviço OpenRGB** no painel e reaplique. O Windows pode pedir elevação.
- O modo de recuperação da RAM passa por azul-claro para redefinir o brilho antes do arco-íris. A sincronização termina ao fechar a barra.

Execute `TadaoBar.exe --test --rgb` para verificar o painel sem enviar cores. O teste registra o resultado em `diagnostico.log` e gera `%TEMP%\TadaoBar-RGB.png`.

## Estrutura

- `Bar.cs` e `Bar.xaml` iniciam a aplicação e definem a interface. O script compila os arquivos C# da raiz e incorpora o XAML.
- `Test*.cs` reúne verificações integradas. Os modos `--test --panels` e `--test --dock` interagem com a interface e gravam `diagnostico.log`.
- `Fonts/` reúne as fontes e suas licenças.
- Abra os [estudos do Game Mode](game-mode-designs/index.html) no navegador após clonar o projeto.
- O [guia de cotas](Cotas/LEIA-ME.txt) descreve a importação de dados locais.

## Dados locais

Backups, binários, logs, atalhos, notas, cotas de uso e configurações pessoais ficam fora do Git. Uma instalação nova começa com os padrões do código. Antes de trocar de máquina, copie separadamente os dados locais que quiser manter.

## Próximas ideias

- Mostrar progresso e conclusão de tarefas de agentes na ilha central.
- Diferenciar jogos e vídeos em tela cheia na seleção de perfis.
- Avaliar os protótipos do Game Mode com métricas de desempenho.
