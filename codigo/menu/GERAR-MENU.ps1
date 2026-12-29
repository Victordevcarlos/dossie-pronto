# Gera DossieProntoMenu.dll e DossieProntoMenu.msix. Só é preciso ao mudar os arquivos desta pasta: os dois já vão prontos no repositório.
# Precisa do Zig 0.16 (o do Filee serve) e do .NET 10.
param([Parameter(Mandatory)][string]$Zig)
$ErrorActionPreference = 'Stop'; Set-Location $PSScriptRoot
$inc = Join-Path (Split-Path $Zig) 'lib\libc\include\any-windows-any'
$tmp = Join-Path $env:TEMP 'dossie-pronto-menu'; New-Item -ItemType Directory -Force $tmp | Out-Null
$env:ZIG_GLOBAL_CACHE_DIR = $env:ZIG_LOCAL_CACHE_DIR = Join-Path $tmp 'zig'
& $Zig cc -target x86_64-windows-gnu -shared -O2 -s -nostdlib -Wall -Wextra -Werror -isystem $inc DossieProntoMenu.c DossieProntoMenu.def -lkernel32 -luser32 -lole32 -lshell32 -lshlwapi '-Wl,--entry=DllMain' -o "$tmp\DossieProntoMenu.dll"
if ($LASTEXITCODE) { throw 'zig falhou' }
Copy-Item "$tmp\DossieProntoMenu.dll" . -Force
Copy-Item empacotar.cs "$tmp\empacotar.cs" -Force # fora da pasta, para o dotnet não deixar arquivos aqui
dotnet run "$tmp\empacotar.cs" -- "$PSScriptRoot\DossieProntoMenu.msix" "$PSScriptRoot\AppxManifest.xml" "$PSScriptRoot\logo.png"
if ($LASTEXITCODE) { throw 'pacote falhou' }
