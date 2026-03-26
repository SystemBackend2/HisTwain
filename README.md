# TwainScanner

แอปพลิเคชัน Windows สำหรับสั่งสแกนเอกสารผ่าน TWAIN driver โดยรับคำสั่งผ่าน WebSocket และ HTTP API

---

## ความต้องการของระบบ (Requirements)

### เครื่อง Client (เครื่องที่เสียบเครื่องสแกน)

| รายการ | รายละเอียด |
|---|---|
| OS | Windows 10 / 11 (32-bit หรือ 64-bit) |
| .NET Runtime | [.NET 6.0 Desktop Runtime (x86)](https://dotnet.microsoft.com/en-us/download/dotnet/6.0) |
| TWAIN Driver | ติดตั้ง driver ของเครื่องสแกนที่ใช้งาน |

> **หมายเหตุ:** ต้องดาวน์โหลด **.NET 6.0 Desktop Runtime** แบบ **x86 (32-bit)** เท่านั้น เนื่องจากโปรแกรมถูก build เป็น x86

### TWAIN Driver ตามรุ่นเครื่องสแกน

| เครื่องสแกน | Driver ที่ต้องติดตั้ง |
|---|---|
| Fujitsu / Ricoh fi-Series | PaperStream IP |
| Canon DR-Series | Canon TWAIN Driver |
| HP ScanJet | HP TWAIN Driver |
| เครื่องอื่นๆ | ดาวน์โหลดจากเว็บผู้ผลิต |

---

## การติดตั้ง (Installation)

1. ติดตั้ง **.NET 6.0 Desktop Runtime x86** (ถ้ายังไม่มี)
2. ติดตั้ง **TWAIN Driver** ของเครื่องสแกนที่ใช้งาน
3. คัดลอกโฟลเดอร์โปรแกรม `TwainScanner` ไปวางในเครื่อง Client เช่น `C:\TwainScanner\`
4. รัน `TwainScanner.exe`
5. โปรแกรมจะแสดงไอคอนที่ System Tray และเริ่มรับคำสั่งที่พอร์ต:
   - **HTTP API:** `http://localhost:8300`
   - **WebSocket:** `ws://localhost:8100`

---

## การใช้งาน API

### ดึงรายชื่อเครื่องสแกน

```
GET http://localhost:8300/apiClient/Wia/GetDeviceWiaALL
```

**Response:**
```json
[
  { "deviceID": "1", "deviceName": "Canon R40 TWAIN" },
  { "deviceID": "2", "deviceName": "PaperStream IP fi-8150U" }
]
```

### สั่งสแกน (WebSocket)

เชื่อมต่อ WebSocket ที่ `ws://localhost:8100` แล้วส่ง:

```json
{
  "Type": "ScanImage",
  "Param": {
    "scannerID": "2",
    "dpi": "200",
    "color": "Gray",
    "barcode": "False",
    "paperSize": "A4",
    "duplex": "False",
    "continueScan": false
  }
}
```

| Parameter | ค่าที่รองรับ |
|---|---|
| `scannerID` | หมายเลขจาก GetDeviceWiaALL |
| `dpi` | `100`, `200`, `300`, `600` |
| `color` | `Color`, `Gray`, `BlackWhite` |
| `paperSize` | `A4`, `A5`, `Letter` |
| `duplex` | `True`, `False` |
| `barcode` | `True`, `False` |

---

## การตั้งค่า (Configuration)

แก้ไขไฟล์ `appsettings.json` ในโฟลเดอร์โปรแกรม:

```json
{
  "AutoUpdate": {
    "Enabled": true,
    "SourcePath": "\\\\10.99.0.12\\ScanAutoUpdate",
    "CheckIntervalMinutes": 30
  }
}
```

| Key | คำอธิบาย |
|---|---|
| `Enabled` | เปิด/ปิด Auto Update (`true`/`false`) |
| `SourcePath` | UNC Path ของ Server ที่เก็บไฟล์ update |
| `CheckIntervalMinutes` | ตรวจสอบ update ทุกกี่นาที (default: 30) |

> ถ้าเครื่องไม่มีสิทธิ์เข้า `SourcePath` หรือ Server ไม่ได้เปิด โปรแกรมจะข้ามการ update เงียบๆ ไม่มี error

---

## การ Update โปรแกรม

### ฝั่ง Server (ผู้ดูแลระบบ)

1. Build โปรแกรม version ใหม่ได้ `TwainScanner.exe`
2. แก้ `<FileVersion>` ใน `TwainScanner.csproj` ให้เป็น version ใหม่ เช่น `1.0.0.1`
3. วางไฟล์ทั้งสองบน Server ที่ `\\10.99.0.12\ScanAutoUpdate\`:

```
C:\ScanAutoUpdate\
  ├── TwainScanner.exe   ← ไฟล์ใหม่ที่ build แล้ว
  └── version.txt        ← ข้อความ version เช่น "1.0.0.1"
```

4. ตั้งค่า **Share Permission** ให้ user ของเครื่อง client มีสิทธิ์ **Read** โฟลเดอร์นี้

### ฝั่ง Client (อัตโนมัติ)

- โปรแกรมจะตรวจสอบ version ทุก **30 นาที** โดยอัตโนมัติ
- ถ้า version บน Server ใหม่กว่า → copy ไฟล์ → **restart อัตโนมัติ**
- หรือกด **Check Update** บนหน้าต่างโปรแกรมเพื่อตรวจสอบทันที

### ขั้นตอนการ Update อัตโนมัติ

```
1. โปรแกรมอ่าน version.txt จาก Server
2. เปรียบเทียบกับ version.txt ของ Client
3. ถ้าต่างกัน → copy TwainScanner.exe มาที่เครื่อง
4. รัน _update.bat (รอ 3 วินาที)
5. แทนที่ไฟล์ exe เก่าด้วยไฟล์ใหม่
6. copy version.txt ใหม่มาที่ Client
7. เปิดโปรแกรมขึ้นมาใหม่อัตโนมัติ
```

---

## Log File

โปรแกรมบันทึก log ที่:
```
<โฟลเดอร์โปรแกรม>\twain_log.txt
```

ใช้สำหรับตรวจสอบปัญหาการสแกน, การ update, และ error ต่างๆ
