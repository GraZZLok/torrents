# Собирает и выкладывает релиз той версии, что указана в src\Version.cs. Нужен gh, вошедший как GraZZLok.
$ErrorActionPreference='Stop'; Set-Location $PSScriptRoot; & .\build.ps1
$v=(Get-Content dist\manifest.json -Raw | ConvertFrom-Json).version; $r='GraZZLok/torrents'; $ErrorActionPreference='Continue'
git add -A; git -c user.name=GraZZLok -c user.email=GraZZLok@users.noreply.github.com commit -qm "Version $v"; git push -q origin main; if($LASTEXITCODE){ throw 'push' }
gh release create "v$v" dist\Torrents_Setup.exe dist\Torrents.zip dist\manifest.json -R $r --latest --title "Торренты $v" --notes "Скачай **Torrents_Setup.exe**: он сам загрузит эту версию. / Download **Torrents_Setup.exe**, it fetches this version for you."; if($LASTEXITCODE){ throw 'release' }
