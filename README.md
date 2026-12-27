# TadaoBar

Barra para Windows em C# e WPF com dock, launcher (Alt + Espaço), organização de janelas, monitor de hardware, controles de áudio, perfis automáticos e acompanhamento de projetos e agentes de IA.

## Compilar e executar

Use Windows x64 com o compilador do .NET Framework 4.x, WPF e o Windows SDK 10.0.26100.0 nos caminhos padrão. Encerre a barra antes de recompilar na mesma pasta. Execute na raiz pelo PowerShell.

```powershell
.\build.cmd
if ($LASTEXITCODE -eq 0) { .\TadaoBar.exe }
```

Mantenha a pasta `Fonts` junto do executável. A barra grava preferências na própria pasta, que precisa permitir escrita.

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
