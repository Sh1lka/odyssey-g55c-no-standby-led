# Samsung Odyssey G5 G55C — Disable Blinking Blue Standby LED (Firmware Patch `1008.4`)

[![Tested on Hardware](https://img.shields.io/badge/Tested%20on%20Hardware-LS27CG552EBXXF-brightgreen)](#verified-on-real-hardware)
[![Firmware](https://img.shields.io/badge/Base%20Firmware-M--C5500GGZA--1008.3-blue)](#compatibility)
[![Diff](https://img.shields.io/badge/Patch%20Size-6%20bytes-orange)](#what-this-patch-changes-6-bytes-total)

> **Русская версия инструкции находится ниже** → [Перейти к описанию на русском](#русская-версия)

A minimal, deterministic **6-byte firmware patch** for **Samsung Odyssey G5 G55C** monitors (`M-C5500GGZA-*`) that completely disables the annoying blinking blue power LED when the monitor enters Standby / Sleep mode (DPMS).

### Why is this needed?
On stock Samsung Odyssey G5 G55C firmware (`M-C5500GGZA-1008.3`), the OSD option **`Menu → System → Power LED On → Working`** only affects the LED during normal operation — **the blue LED still blinks continuously in Standby/Sleep** (both during the initial DPMS transition and in deep standby). DDC/CI (`VCP 0xD6 = 0x05`) is also blocked in stock firmware.

This patch fixes that cleanly in firmware by changing only **6 bytes** (keeping the 8051 bootloader, STBC, USB updater, and all 25 EDID blocks 100% byte-identical to stock).

---

## Verified on Real Hardware
- **Model:** Samsung Odyssey G5 G55C 27" (`LS27CG552EBXXF`, `SAM7486`)
- **Upgrade path:** `M-C5500GGZA-1008.3` → `M-C5500GGZA-1008.4[C0F1].img` via USB `SERVICE` port
- **Result:** Flashed cleanly; when Windows puts the display to sleep / Standby, **the blue LED stays completely OFF** (no blinking).

---

## Compatibility
⚠️ **ONLY for monitors running the `M-C5500GGZA-*` firmware branch** (Samsung Odyssey G5 G55C 27" / 32", e.g., `LS27CG552*`, `LS32CG552*`).

Check your current firmware before doing anything:
**`OSD Menu → Support → Information → Software Version`**
- ✅ Must start with **`M-C5500GGZA-`** (e.g. `M-C5500GGZA-1008.3` or older `100x.x`).
- ❌ Do **NOT** flash on other Odyssey G5 models (e.g. G50A, G55A, G55T, G52A) with a different firmware prefix.

> **Disclaimer:** Flashing modified monitor firmware is done **at your own risk**. Do **not** unplug power or the USB drive while updating.

---

## Download & Installation

### 1. Get the patched firmware
- **Option A (Pre-built):** Download `M-C5500GGZA-1008.4.zip` from **[Releases](https://github.com/Sh1lka/odyssey-g55c-no-standby-led/releases/latest)** and extract `M-C5500GGZA-1008.4[C0F1].img` (it is zipped so GitHub does not strip the `[` `]` brackets required by the monitor's updater).
  - Extracted file: `M-C5500GGZA-1008.4[C0F1].img` (`3,449,760` bytes)
  - `sum16`: `0xC0F1`
  - SHA-256: `489285a107545e3d7d80dfb7f3505cbb38c7f2ce7f17598aecaab9eab9a7df07`
- **Option B (Build it yourself from Samsung's official image):**
  1. Download the official Samsung `M-C5500GGZA-1008.3[C145].img` from Samsung Support (SHA-256: `a03692a23cc882857d28516adc29e8cd2cca78e6b5b6a2c98b8caf0c16a72bd1`).
  2. Compile and run `BuildNoStandbyLed.cs` using Windows' built-in .NET C# compiler (no extra tools required):
     ```powershell
     & "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo BuildNoStandbyLed.cs
     .\BuildNoStandbyLed.exe "M-C5500GGZA-1008.3[C145].img"
     ```
  3. Verify the output SHA-256 matches `489285a107545e3d7d80dfb7f3505cbb38c7f2ce7f17598aecaab9eab9a7df07`.

### 2. Prepare the USB flash drive (IMPORTANT!)
90% of **"No update files found"** errors on Samsung Odyssey monitors are caused by USB drive partitioning. The monitor's 8051 USB host **does NOT read GPT partitions, exFAT, or NTFS**:

- Partition scheme: **MBR** (Windows' standard right-click Format does *not* convert GPT to MBR!)
- File system: **FAT32** (a **2 GB primary active partition** works most reliably)
- Drive type: **USB 2.0** (2–32 GB) recommended
- Copy **`M-C5500GGZA-1008.4[C0F1].img`** to the **root** of the drive (do not rename it, do not put it in a folder)

You can prepare the USB drive automatically using **[Rufus](https://rufus.ie/)** (`Non bootable` → `MBR` → `FAT32`) or the included `PrepareUsb.ps1` script (run as Administrator).

### 3. Flash the monitor
1. Safely eject the USB drive from your PC.
2. Plug it into the monitor's **USB `SERVICE`** port and wait 5–10 seconds.
3. Open **`OSD Menu → Support → Software Update`**.
4. Confirm updating to **`1008.4`** and wait until the monitor finishes and reboots automatically.

---

## What This Patch Changes (6 bytes total)

Base image: official `M-C5500GGZA-1008.3[C145].img` (Novatek NT68500 dual-core: SPARC V8 Big-Endian + 8051 STBC).

| File Offset | SPARC VA | Function | Original | Patched | Purpose |
|---|---|---|---|---|---|
| `0x18C341` | `0x15E340` | `SetIndicator` | `0x16` (`or %i1, %i3, %o1`) | `0x2E` (`andn %i1, %i3, %o1`) | Forces STBC 8051 deep-standby blink "ON" phase (`Indicator_ConfigOn`, mailbox cmd 25) to clear the LED GPIO bit (OFF). |
| `0x18C3B9` | `0x15E3B8` | `SetIndicator` (UART branch) | `0x16` (`or %i1, %i3, %o1`) | `0x2E` (`andn %i1, %i3, %o1`) | Same fix in the UART-debug branch of `SetIndicator`. |
| `0x1B891C..0x1B891F` | `0x18A91C` | `SecLibCommon_LedToggle` | `02 80 00 04` (`be 0x18A92C`) | `01 00 00 00` (`nop`) | Disables Phase-1 DPMS blinking so `SecLibCommon_LedToggle` always calls `SecHalBoard_SetKeyLedOff`. |
| `0x273369` | `0x245669` | Embedded version string | `0x33` (`'3'`) | `0x34` (`'4'`) | Bumps `M-C5500GGZA-1008.3` → `1008.4` so `USBCop_CheckVersion` accepts the update. |

- Records `0, 1, 2, 3, 4, 7, 8, 9` (8051 Bootloader, STBC, USB Updater, etc.) and all **25 EDID blocks** are **100% untouched**.
- Records `5` and `6` use sentinel header checksum `0xFFFFFFFF`, matching Samsung's stock container format.

---

## Credits
- Reverse engineering of the Novatek NT68500 / Odyssey G5 container format builds on the open-source research by [c8dhjp4tyv-bit/odyssey-g5-firmware-research](https://github.com/c8dhjp4tyv-bit/odyssey-g5-firmware-research).

---

## Русская версия

Минимальный патч прошивки (всего **6 байт**) для монитора **Samsung Odyssey G5 G55C** (`M-C5500GGZA-*`), полностью отключающий раздражающее мигание синего светодиода в режиме ожидания / сна (Standby / DPMS).

### Проблема
На заводской прошивке `M-C5500GGZA-1008.3` переключение пункта **`Меню → Система → Вкл. индик. пит. → Работа`** не убирает мигание синего индикатора после гашения экрана / сна ПК. Этот патч отключает мигание в обеих фазах сна (DPMS на SPARC и глубокий сон в STBC 8051).

### Проверено на реальном мониторе
- Модель: **Samsung Odyssey G5 G55C 27" (`LS27CG552EBXXF`)**
- Обновление `1008.3 → 1008.4` прошло штатно через USB-порт `SERVICE`.
- При уходе монитора/ПК в сон синий индикатор **полностью погашен и не мигает**.

### Совместимость
⚠️ **ТОЛЬКО для мониторов с прошивкой ветки `M-C5500GGZA-*`** (`Меню → Поддержка → Информация → Версия ПО`). Не прошивайте на другие модели с другим префиксом прошивки!

### Установка
1. Скачайте архив `M-C5500GGZA-1008.4.zip` из раздела **[Releases](https://github.com/Sh1lka/odyssey-g55c-no-standby-led/releases/latest)** и распакуйте файл `M-C5500GGZA-1008.4[C0F1].img` (либо соберите сами из официальной `1008.3` с помощью `BuildNoStandbyLed.cs`).
2. **Подготовьте флешку строго в `MBR + FAT32`** (оптимально — один основной активный раздел на 2 ГБ, флешка USB 2.0). Если монитор пишет *«Обновление не найдено»*, почти всегда причина в таблице разделов GPT или exFAT/NTFS — переразметьте флешку через **Rufus** (`Незагрузочный образ` + `MBR` + `FAT32`) или скрипт `PrepareUsb.ps1`.
3. Скопируйте `M-C5500GGZA-1008.4[C0F1].img` строго в **корень флешки** (не переименовывая).
4. Вставьте флешку в порт **USB `SERVICE`** на мониторе, подождите 5–10 секунд и запустите **`Меню → Поддержка → Обновление ПО`**.
5. Дождитесь окончания прошивки и автоматической перезагрузки (не выключайте питание во время процесса).
