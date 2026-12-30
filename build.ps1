# Собирает dist\Torrents.zip, dist\manifest.json и dist\Torrents_Setup.exe
$ErrorActionPreference='Stop'; Set-Location $PSScriptRoot
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; $ver=[regex]::Match((Get-Content src\Version.cs -Raw),'Version = "([\d.]+)"').Groups[1].Value
if((Get-Content www\private\index.html -Raw) -notmatch [regex]::Escape("app.js?v=$ver")){ throw "index.html: v=$ver" }
if(Test-Path dist){ Remove-Item dist -Recurse -Force }; $p='dist\pack'; New-Item -ItemType Directory "$p\app" | Out-Null
$com='/nologo','/codepage:65001','/optimize','/platform:x64','/target:winexe','/win32icon:src\icon.ico','/res:src\icon.ico,icon.ico','/win32manifest:src\app.manifest','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll'
& $csc $com /r:System.Security.dll /r:lib\Microsoft.Web.WebView2.Core.dll /r:lib\Microsoft.Web.WebView2.WinForms.dll "/out:$p\Torrents.exe" src\Torrents.cs src\Skin.cs src\Version.cs; if($LASTEXITCODE){ throw 'Torrents.exe' }
& $csc $com /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll '/res:src\icon.png,icon.png' '/out:dist\Torrents_Setup.exe' src\Setup.cs src\Skin.cs src\Version.cs; if($LASTEXITCODE){ throw 'Setup.exe' }
Copy-Item lib\*.dll "$p\app"; Copy-Item www,licenses $p -Recurse
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$z=[IO.Compression.ZipFile]::Open("$PWD\dist\Torrents.zip",'Create'); Get-ChildItem $p -Recurse -File | %{ [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$_.FullName,$_.FullName.Substring("$PWD\$p\".Length).Replace('\','/')) }; $z.Dispose()
$m=[ordered]@{ version=$ver; file='Torrents.zip'; sha256=(Get-FileHash dist\Torrents.zip).Hash.ToLower(); qbittorrent=[ordered]@{ version='5.3.2'; url='https://sourceforge.net/projects/qbittorrent/files/qbittorrent-win32/qbittorrent-5.3.2/qbittorrent_5.3.2_x64_setup.exe/download'; sha256='be11da32eeaedba833c0c05a01f763f0528c41afd020addfdf0f5c9b8d2f0984' } }
[IO.File]::WriteAllText("$PWD\dist\manifest.json",($m | ConvertTo-Json)); Get-ChildItem dist -File | select Name,Length
