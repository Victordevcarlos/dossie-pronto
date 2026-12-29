@echo off
rem Gera o instalador com o compilador C# que ja vem no Windows.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:anycpu /codepage:65001 /win32icon:app.ico /res:menu\DossieProntoMenu.dll,DossieProntoMenu.dll /res:menu\DossieProntoMenu.msix,DossieProntoMenu.msix /out:"..\Instalar Dossie Pronto.exe" /r:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll Motor.cs Tela.cs Atualiza.cs Comprime.cs MenuWindows.cs Programa.cs
pause
