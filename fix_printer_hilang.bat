@echo off
title Penanganan Printer Hilang Setelah Restart Spooler (Win 11 - Win 10)
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [ERROR] Jalankan script ini dengan klik kanan ^> Run as administrator!
    pause
    exit /b 1
)

:MENU
cls
echo ====================================================================
echo   PENANGANAN PRINTER HILANG SETELAH RESTART SPOOLER (WIN 11)
echo ====================================================================
echo   Pilih metode penanganan:
echo.
echo   [1] Perbaiki Spooler ^& Pasang Permanen (Global / Per-Machine)
echo       - Bersihkan cache spooler, fix registry, pasang permanen,
echo         lalu verifikasi setelah restart spooler.
echo.
echo   [2] Pasang via Local Port (100%% Anti-Hilang) [REKOMENDASI]
echo       - Printer didaftarkan sebagai Local Printer ke port \\IP\Share.
echo       - Tidak akan hilang meski Spooler direstart / PC Win 10 mati.
echo.
echo   [3] Pasang Auto-Reconnect Otomatis (Task Scheduler)
echo       - Otomatis menyambung ulang printer tiap Spooler direstart
echo         atau saat login ke Windows.
echo.
echo   [4] Hapus Auto-Reconnect Otomatis
echo   [5] Keluar
echo ====================================================================
set "PILIH="
set /p PILIH=Masukkan pilihan (1-5): 

if "%PILIH%"=="1" goto MODE_GLOBAL
if "%PILIH%"=="2" goto MODE_LOCALPORT
if "%PILIH%"=="3" goto MODE_TASK
if "%PILIH%"=="4" goto MODE_REMOVE_TASK
if "%PILIH%"=="5" exit /b 0
echo Pilihan tidak valid.
timeout /t 2 >nul
goto MENU

:INPUT_DATA
echo.
set "PRINTER_IP="
set "PRINTER_SHARE="
set "WIN10_USER="
set "WIN10_PASS="
set /p PRINTER_IP=Masukkan IP PC Windows 10 (contoh 192.168.1.10): 
set /p PRINTER_SHARE=Masukkan ShareName Printer (contoh EpsonL3110): 
set /p WIN10_USER=Username Windows 10 (kosongkan jika tanpa password): 
if not "%WIN10_USER%"=="" set /p WIN10_PASS=Password Windows 10: 
if "%PRINTER_IP%"=="" (
    echo [ERROR] IP tidak boleh kosong!
    pause
    exit /b 1
)
if "%PRINTER_SHARE%"=="" (
    echo [ERROR] ShareName printer tidak boleh kosong!
    pause
    exit /b 1
)
exit /b 0

:FIX_BASE
echo.
echo [+] Menerapkan fix Registry RPC ^& SMB Windows 11...
reg add "HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC" /v RpcUseNamedPipeProtocol /t REG_DWORD /d 1 /f >nul
reg add "HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC" /v RpcProtocols /t REG_DWORD /d 7 /f >nul
reg add "HKLM\SYSTEM\CurrentControlSet\Control\Print" /v RpcAuthnLevelPrivacyEnabled /t REG_DWORD /d 0 /f >nul
reg add "HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters" /v AllowInsecureGuestAuth /t REG_DWORD /d 1 /f >nul
reg add "HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters" /v RequireSecuritySignature /t REG_DWORD /d 0 /f >nul

echo [+] Membersihkan antrean Spooler yang macet ^& mengatur startup Auto...
net stop spooler /y >nul 2>&1
del /q /f /s "%SystemRoot%\System32\spool\PRINTERS\*.*" >nul 2>&1
sc config spooler start= auto >nul 2>&1
net start spooler >nul 2>&1

echo [+] Membuka sesi SMB ke %PRINTER_IP%...
net use "\\%PRINTER_IP%\IPC$" /delete /y >nul 2>&1
if "%WIN10_USER%"=="" (
    net use "\\%PRINTER_IP%\IPC$" "" /user:"" >nul 2>&1
) else (
    cmdkey /add:%PRINTER_IP% /user:"%WIN10_USER%" /pass:"%WIN10_PASS%" >nul 2>&1
    net use "\\%PRINTER_IP%\IPC$" "%WIN10_PASS%" /user:"%WIN10_USER%" /persistent:yes >nul 2>&1
)
exit /b 0

:MODE_GLOBAL
call :INPUT_DATA
if errorlevel 1 goto MENU
call :FIX_BASE

echo.
echo [1/3] Mendaftarkan printer secara Global (Per-Machine /ga)...
rundll32 printui.dll,PrintUIEntry /ga /n "\\%PRINTER_IP%\%PRINTER_SHARE%" /q

echo [2/3] Merestart Print Spooler untuk mengaktifkan koneksi Global...
net stop spooler /y >nul 2>&1
net start spooler >nul 2>&1
timeout /t 3 /nobreak >nul

echo [3/3] Memastikan printer muncul di sesi aktif ^& verifikasi...
powershell -NoProfile -Command "$path = '\\' + $env:PRINTER_IP + '\' + $env:PRINTER_SHARE; try { Add-Printer -ConnectionName $path -ErrorAction SilentlyContinue } catch {}; $found = Get-Printer | Where-Object { $_.Name -like ('*' + $env:PRINTER_SHARE + '*') }; if ($found) { Write-Host '[BERHASIL] Printer tetap terdeteksi setelah restart Spooler:' -ForegroundColor Green; $found | Select-Object Name, PortName, PrinterStatus | Format-Table -AutoSize } else { Write-Host '[PERINGATAN] Printer belum terlihat. Coba gunakan Metode [2] Local Port.' -ForegroundColor Yellow }"

echo.
pause
goto MENU

:MODE_LOCALPORT
call :INPUT_DATA
if errorlevel 1 goto MENU
call :FIX_BASE

echo.
set "LOCAL_PRINTER_NAME="
set /p LOCAL_PRINTER_NAME=Masukkan nama printer yang diinginkan di Win 11 (contoh Epson_Jaringan): 
if "%LOCAL_PRINTER_NAME%"=="" set "LOCAL_PRINTER_NAME=%PRINTER_SHARE%_Jaringan"

echo.
echo Daftar driver printer yang sudah terinstall di PC Windows 11 ini:
powershell -NoProfile -Command "$drivers = @(Get-PrinterDriver | Sort-Object Name); if ($drivers.Count -eq 0) { Write-Host '[ERROR] Belum ada driver printer terinstall. Install driver printer dulu lalu jalankan lagi.' -ForegroundColor Red; exit 1 }; for ($i = 0; $i -lt $drivers.Count; $i++) { Write-Host ('  [' + ($i + 1) + '] ' + $drivers[$i].Name) }; $idx = Read-Host 'Pilih nomor driver printer yang sesuai'; if ($idx -notmatch '^\d+$' -or [int]$idx -lt 1 -or [int]$idx -gt $drivers.Count) { Write-Host '[ERROR] Nomor driver tidak valid.' -ForegroundColor Red; exit 1 }; $chosenDriver = $drivers[[int]$idx - 1].Name; $portName = '\\' + $env:PRINTER_IP + '\' + $env:PRINTER_SHARE; Write-Host ('[+] Membuat Local Port: ' + $portName) -ForegroundColor Cyan; if (-not (Get-PrinterPort -Name $portName -ErrorAction SilentlyContinue)) { Add-PrinterPort -Name $portName -ErrorAction Stop }; if (Get-Printer -Name $env:LOCAL_PRINTER_NAME -ErrorAction SilentlyContinue) { Remove-Printer -Name $env:LOCAL_PRINTER_NAME -ErrorAction SilentlyContinue }; Write-Host ('[+] Membuat Local Printer: ' + $env:LOCAL_PRINTER_NAME + ' (' + $chosenDriver + ')') -ForegroundColor Cyan; Add-Printer -Name $env:LOCAL_PRINTER_NAME -DriverName $chosenDriver -PortName $portName -ErrorAction Stop; Write-Host '[+] Menguji restart Print Spooler...' -ForegroundColor Cyan; Restart-Service Spooler -Force; Start-Sleep -Seconds 2; $check = Get-Printer -Name $env:LOCAL_PRINTER_NAME -ErrorAction SilentlyContinue; if ($check) { Write-Host '[BERHASIL] Printer tetap aman dan ada setelah restart Spooler!' -ForegroundColor Green; $check | Select-Object Name, DriverName, PortName | Format-Table -AutoSize } else { Write-Host '[GAGAL] Printer tidak ditemukan setelah restart Spooler.' -ForegroundColor Red }"

echo.
pause
goto MENU

:MODE_TASK
call :INPUT_DATA
if errorlevel 1 goto MENU
call :FIX_BASE

echo.
echo [+] Membuat script pemulihan otomatis di C:\ProgramData\PrinterAutoReconnect ...
set "TASK_DIR=C:\ProgramData\PrinterAutoReconnect"
if not exist "%TASK_DIR%" mkdir "%TASK_DIR%"

powershell -NoProfile -Command "$q=[char]34; $ip=$env:PRINTER_IP.Replace('''',''''''); $sh=$env:PRINTER_SHARE.Replace('''',''''''); $u=$env:WIN10_USER.Replace('''',''''''); $p=$env:WIN10_PASS.Replace('''',''''''); $L=@('Start-Sleep -Seconds 4','if ((Get-Service Spooler -ErrorAction SilentlyContinue).Status -ne ''Running'') { exit 0 }',('$ip = '''+$ip+''''),('$share = '''+$sh+''''),('$path = '+$q+'\\$ip\$share'+$q),('if ([string]::IsNullOrEmpty('''+$u+''')) { & net.exe use '+$q+'\\$ip\IPC$'+$q+' '+$q+$q+' /user:'+$q+$q+' 2>$null | Out-Null } else { & net.exe use '+$q+'\\$ip\IPC$'+$q+' '''+$p+''' /user:'''+$u+''' /persistent:yes 2>$null | Out-Null }'),('$exists = Get-Printer -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $path -or $_.Name -like ('+$q+'*'+$q+' + $share + '+$q+'*'+$q+') }'),('if (-not $exists) { try { Add-Printer -ConnectionName $path -ErrorAction Stop } catch { Start-Process rundll32.exe -ArgumentList ('+$q+'printui.dll,PrintUIEntry /in /q /n `'+$q+$q+' + $path + '+$q+'`'+$q+$q+') -Wait } }')); Set-Content -Path 'C:\ProgramData\PrinterAutoReconnect\reconnect_printer.ps1' -Value $L -Encoding UTF8"

echo [+] Mendaftarkan Task Scheduler (trigger: Login ^& Restart Print Spooler)...
powershell -NoProfile -Command "$q=[char]34; $xml=('<?xml version={0}1.0{0} encoding={0}UTF-16{0}?><Task version={0}1.2{0} xmlns={0}http://schemas.microsoft.com/windows/2004/02/mit/task{0}><Triggers><LogonTrigger><Enabled>true</Enabled><Delay>PT10S</Delay></LogonTrigger><EventTrigger><Enabled>true</Enabled><Delay>PT5S</Delay><Subscription>&lt;QueryList&gt;&lt;Query Id={0}0{0} Path={0}System{0}&gt;&lt;Select Path={0}System{0}&gt;*[System[Provider[@Name=''Service Control Manager''] and EventID=7036] and EventData[Data[@Name=''param1'']=''Print Spooler'']]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription></EventTrigger></Triggers><Principals><Principal id={0}Author{0}><GroupId>S-1-5-32-545</GroupId><RunLevel>LeastPrivilege</RunLevel></Principal></Principals><Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><StartWhenAvailable>true</StartWhenAvailable><RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable><Enabled>true</Enabled><Hidden>true</Hidden></Settings><Actions Context={0}Author{0}><Exec><Command>powershell.exe</Command><Arguments>-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File {0}C:\ProgramData\PrinterAutoReconnect\reconnect_printer.ps1{0}</Arguments></Exec></Actions></Task>' -f $q); Set-Content -Path 'C:\ProgramData\PrinterAutoReconnect\task.xml' -Value $xml -Encoding Unicode; schtasks /create /tn 'AutoReconnectPrinterJaringan' /xml 'C:\ProgramData\PrinterAutoReconnect\task.xml' /f"

echo.
if %errorlevel% equ 0 (
    echo [BERHASIL] Auto-Reconnect aktif! Setiap Print Spooler restart atau Windows login,
    echo            printer \\%PRINTER_IP%\%PRINTER_SHARE% akan otomatis disambungkan kembali.
) else (
    echo [GAGAL] Gagal membuat Task Scheduler.
)
echo.
pause
goto MENU

:MODE_REMOVE_TASK
echo.
echo [+] Menghapus Task Scheduler AutoReconnectPrinterJaringan...
schtasks /delete /tn "AutoReconnectPrinterJaringan" /f
if exist "C:\ProgramData\PrinterAutoReconnect" rmdir /s /q "C:\ProgramData\PrinterAutoReconnect"
echo Selesai.
pause
goto MENU
