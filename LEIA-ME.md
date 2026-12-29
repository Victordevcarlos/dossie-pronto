# Dossiê Pronto

Junta os documentos do cliente em um PDF só: comprador, formulários, imóvel, vendedor e extratos.
Usa o Filee instalado no computador para juntar.

- **Instalar ou atualizar:** `Instalar Dossie Pronto.exe`
- **Programa instalado em:** `%LOCALAPPDATA%\Programs\DossiePronto`
- **Pastas e opções escolhidas:** `%APPDATA%\JuntarDossie`
- **Dossiês prontos:** na pasta de cada cliente, como `NOME - DOSSIE.pdf`

## Código

| Arquivo | O que tem |
|---|---|
| `Motor.cs` | Ordem dos documentos, regras de nome, extratos e chamada do Filee |
| `Tela.cs` | Janela principal e janela de pastas |
| `Atualiza.cs` | Aviso de versão nova pelo GitHub |
| `Comprime.cs` | Janelinha do "Comprimir PDF" do botão direito do Windows |
| `MenuWindows.cs` | Opção no botão direito do Windows, clássica e do Windows 11 |
| `menu\` | Componente do menu do Windows 11, adaptado do Filee. `GERAR-MENU.ps1` só é preciso ao mudar essa pasta |
| `Programa.cs` | Instalação, atalhos, configurações e número da versão |

Para gerar o instalador no Windows: `codigo\COMPILAR.cmd`.
A cada publicação, mude `Versao` em `Programa.cs`.
