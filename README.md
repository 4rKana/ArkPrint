# ArkPrint

Aplikasi desktop Windows (**C# / .NET 8 WPF**, gaya klasik 2000-an / WinRAR, bahasa **ID & EN**) dan kumpulan script bantu untuk **mendeteksi dan memperbaiki 15 error koneksi printer jaringan** (Windows 10 ↔ Windows 11, Printer LAN/Wi-Fi, WSD, Port 9100, LPR 515, dan IPP/CUPS 631).

## Unduh Versi Siap Pakai (Standalone `.exe`)

Tidak perlu install .NET 8 atau compile sendiri — langsung unduh 1 file `ArkPrint.exe` mandiri di halaman **Releases**:

- **Download:** https://github.com/4rKana/ArkPrint/releases/latest

## Fitur Utama (v2.0)

1. **Mode Client (SMB Sharing)**
   - Diagnosis otomatis Ping, Port `445` (SMB), `135` (RPC), `9100`, `515`, `631`, kecocokan subnet, profil jaringan (*Public/Private*), layanan inti (`Spooler`, `RpcSs`, `RpcEptMapper`, `MpsSvc`, `LanmanWorkstation`, `fdPHost`), modul `mscms.dll`, dan Registry RPC/SMB Windows 10/11.
   - Perbaikan 1-klik (`RpcUseNamedPipeProtocol`, `RpcProtocols`, `RpcAuthnLevelPrivacyEnabled`, `AllowInsecureGuestAuth`, `RequireSecuritySignature`, `PointAndPrint`), autentikasi SMB (`cmdkey` + `net use`), koneksi Global (`/ga`), **Local Port Anti-Hilang** (`\\IP\Share`), dan **Auto-Reconnect Task Scheduler** (trigger Login & Event 7036 Print Spooler).
2. **Mode Server / Host (Win 10 & Win 11)**
   - Deteksi otomatis versi Windows Host (Windows 10 maupun Windows 11).
   - Membuka Firewall *File & Printer Sharing* (`FPS-*`) untuk lintas subnet (`RemoteAddress = Any`), mengaktifkan SMB2, menerapkan fix Registry Host, dan fitur **Share Printer Lokal 1-klik**.
3. **Printer LAN / Wi-Fi & IPP/CUPS**
   - Deteksi & **1-klik konversi Port WSD → Standard TCP/IP Port (9100)** dengan `SNMP Status = Off` untuk mengatasi status *Offline*.
   - Menonaktifkan SNMP di semua port TCP/IP (mengatasi *Timeout* & `0x000003e3`).
   - Pasang Printer LAN via **RAW Port 9100** atau **LPR Port 515**.
   - Pengujian langsung endpoint **IPP / CUPS Port 631** dengan deteksi kode HTTP `401`, `403`, `404`, `426`, dan `200`.
4. **Spooler, Driver & Cache CSR**
   - Pembersihan antrean macet (`spool\PRINTERS`), pemulihan `mscms.dll` (`0x0000007e`), pembersihan cache registry *Client Side Rendering* (`0x00000002`), dan *Test Page*.
5. **Kamus & Quick Fix 15 Kode Error + Event Viewer Translator**
   - Mendukung: `0x0000011b`, `0x00000709`, `0x00000bc4`, `0x00000005`, `0x0000052e`, `0x000006ba`, `0x000006d9`, `0x00000040`, `0x00000035` (Error 53), `0x00000002`, `0x0000007c`/`0x0000007e`, `0x000003e3`, *WSD Offline*, *Timeout 9100/515*, dan *IPP/CUPS 401/403/404*.

## Isi Repository

- `ArkPrint/` — Source code aplikasi C# (.NET 8 WPF).
- `printer.bat` — Script batch cepat untuk menghubungkan printer jaringan (Win 11 → Win 10).
- `fix_printer_hilang.bat` — Script batch penanganan printer hilang setelah restart Print Spooler (Global `/ga`, Local Port, & Auto-Reconnect).

## Cara Build & Menjalankan

Membutuhkan **.NET 8 SDK** di Windows:

```powershell
dotnet build .\ArkPrint\ArkPrint.csproj -c Release
dotnet publish .\ArkPrint\ArkPrint.csproj -c Release -o .\ArkPrint\publish
```

Untuk membuat 1 file `.exe` mandiri (tanpa perlu .NET Runtime di PC tujuan, memerlukan koneksi internet saat publish):

```powershell
dotnet publish .\ArkPrint\ArkPrint.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\ArkPrint\publish-standalone
```

Jalankan `ArkPrint.exe` (otomatis meminta izin **Administrator / UAC**).
