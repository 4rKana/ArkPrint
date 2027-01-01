@echo off
title Hubungkan Printer Jaringan (Windows 11 ke Windows 10)
net session >nul 2>&1
if %errorlevel% neq 0 (
    echo [ERROR] Jalankan script ini dengan klik kanan ^> Run as administrator!
    pause
    exit /b 1
)

echo ========================================================
echo   HUBUNGKAN PRINTER SHARING (WINDOWS 11 -^> WINDOWS 10)
echo ========================================================
set /p PRINTER_IP=Masukkan IP PC Windows 10 (contoh 192.168.1.10): 
set /p PRINTER_SHARE=Masukkan ShareName Printer (contoh EpsonL3110): 
set /p WIN10_USER=Username Windows 10 (kosongkan jika tanpa password): 
set "WIN10_PASS="
if not "%WIN10_USER%"=="" set /p WIN10_PASS=Password Windows 10: 

echo.
echo [1/5] Mengecek koneksi jaringan ke %PRINTER_IP%...
ping -n 2 %PRINTER_IP% >nul
if %errorlevel% neq 0 (
    echo [PERINGATAN] Ping ke %PRINTER_IP% gagal! Pastikan kedua PC tidak terisolasi router/AP Isolation.
) else (
    echo [OK] Ping ke %PRINTER_IP% berhasil.
)

powershell -NoProfile -Command "$r = Test-NetConnection -ComputerName $env:PRINTER_IP -Port 445 -WarningAction SilentlyContinue; if ($r.TcpTestSucceeded) { Write-Host '[OK] Port 445 (SMB) dapat dijangkau.' -ForegroundColor Green } else { Write-Host '[GAGAL] Port 445 tidak bisa diakses. Jalankan script Win 10 dulu atau cek router/subnet.' -ForegroundColor Red }"

echo.
echo [2/5] Mengubah profil jaringan Public ke Private...
powershell -NoProfile -Command "Get-NetConnectionProfile | Where-Object { $_.NetworkCategory -eq 'Public' } | Set-NetConnectionProfile -NetworkCategory Private"

echo [3/5] Menerapkan fix Registry RPC ^& SMB Windows 11 (22H2/23H2/24H2)...
reg add "HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC" /v RpcUseNamedPipeProtocol /t REG_DWORD /d 1 /f >nul
reg add "HKLM\SOFTWARE\Policies\Microsoft\Windows NT\Printers\RPC" /v RpcProtocols /t REG_DWORD /d 7 /f >nul
reg add "HKLM\SYSTEM\CurrentControlSet\Control\Print" /v RpcAuthnLevelPrivacyEnabled /t REG_DWORD /d 0 /f >nul
reg add "HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters" /v AllowInsecureGuestAuth /t REG_DWORD /d 1 /f >nul
reg add "HKLM\SYSTEM\CurrentControlSet\Services\LanmanWorkstation\Parameters" /v RequireSecuritySignature /t REG_DWORD /d 0 /f >nul

echo [4/5] Merestart Print Spooler dan autentikasi SMB...
net stop spooler >nul 2>&1
net start spooler >nul 2>&1
net use "\\%PRINTER_IP%\IPC$" /delete /y >nul 2>&1

if "%WIN10_USER%"=="" (
    net use "\\%PRINTER_IP%\IPC$" "" /user:""
) else (
    cmdkey /add:%PRINTER_IP% /user:"%WIN10_USER%" /pass:"%WIN10_PASS%" >nul
    net use "\\%PRINTER_IP%\IPC$" "%WIN10_PASS%" /user:"%WIN10_USER%" /persistent:yes
)

echo.
echo [5/5] Menghubungkan printer \\%PRINTER_IP%\%PRINTER_SHARE% ...
powershell -NoProfile -Command "try { Add-Printer -ConnectionName ('\\' + $env:PRINTER_IP + '\' + $env:PRINTER_SHARE) -ErrorAction Stop; Write-Host '[BERHASIL] Printer berhasil terhubung!' -ForegroundColor Green } catch { Write-Host ('[INFO] Gagal via Add-Printer: ' + $_.Exception.Message) -ForegroundColor Yellow; Write-Host 'Mencoba metode alternatif (PrintUI)...'; Start-Process rundll32.exe -ArgumentList ('printui.dll,PrintUIEntry /in /n \"\\' + $env:PRINTER_IP + '\' + $env:PRINTER_SHARE + '\"') -Wait }"

echo.
echo Selesai. Cek daftar printer di Settings ^> Bluetooth ^& devices ^> Printers ^& scanners.
pause