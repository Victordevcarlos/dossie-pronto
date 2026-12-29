#!/bin/sh
# uso: build.sh [saida.exe] [-define:TESTE]. Compila para .NET Framework 4 (já vem no Windows).
O="${1:-Instalar-Dossie-Pronto.exe}"; shift
mcs -target:winexe -platform:anycpu -codepage:utf8 -win32icon:app.ico -resource:menu/DossieProntoMenu.dll,DossieProntoMenu.dll -resource:menu/DossieProntoMenu.msix,DossieProntoMenu.msix -out:"$O" "$@" -r:System.Windows.Forms,System.Drawing,System.Web.Extensions Motor.cs Tela.cs Atualiza.cs Comprime.cs MenuWindows.cs Programa.cs
