using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;

// Deterministic 6-byte firmware patcher & verifier for Samsung Odyssey G5 G55C (M-C5500GGZA-1008.3 -> 1008.4)
// Disables blinking blue Standby LED in both DPMS Phase 1 (SPARC) and deep standby (STBC 8051).
//
// Build (Windows built-in .NET 4.x compiler):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo BuildNoStandbyLed.cs
// Run:
//   BuildNoStandbyLed.exe [path_to_M-C5500GGZA-1008.3[C145].img] [output_directory]
class BuildNoStandbyLed {
    const int EXPECTED_SIZE = 3449760;
    const string EXPECTED_STOCK_SHA256 = "a03692a23cc882857d28516adc29e8cd2cca78e6b5b6a2c98b8caf0c16a72bd1";
    const ushort EXPECTED_STOCK_SUM16 = 0xC145;

    // 1) SecLibCommon_LedToggle @ VA 0x18A91C (file 0x1B891C):
    //    02 80 00 04 (be 0x18A92C) -> 01 00 00 00 (nop)
    const int OFF_LED_TOGGLE_BRANCH = 0x1B891C;
    const uint INSN_LED_TOGGLE_ORIG = 0x02800004;
    const uint INSN_LED_TOGGLE_NEW  = 0x01000000;

    // 2) SetIndicator @ VA 0x15E340 (file 0x18C340) & UART debug branch @ VA 0x15E3B8 (file 0x18C3B8):
    //    92 16 40 1B (or %i1, %i3, %o1) -> 92 2E 40 1B (andn %i1, %i3, %o1)
    const int OFF_SET_IND_MAIN = 0x18C340;
    const int OFF_SET_IND_DBG  = 0x18C3B8;
    const uint INSN_SET_IND_ORIG = 0x9216401B;
    const uint INSN_SET_IND_NEW  = 0x922E401B;

    // 3) Embedded canonical version @ VA 0x245658 (file 0x273358):
    //    "M-C5500GGZA-1008.3" -> "M-C5500GGZA-1008.4"
    const int OFF_VERSION_STR = 0x273358;
    const string ORIG_VER_STR = "M-C5500GGZA-1008.3";
    const string NEW_VER_STR  = "M-C5500GGZA-1008.4";

    static void Require(bool cond, string msg) {
        if (!cond) {
            Console.Error.WriteLine("FATAL VERIFICATION ERROR: " + msg);
            Environment.Exit(1);
        }
    }

    static uint ReadU32BE(byte[] b, int off) {
        return ((uint)b[off] << 24) | ((uint)b[off + 1] << 16) | ((uint)b[off + 2] << 8) | b[off + 3];
    }

    static void WriteU32BE(byte[] b, int off, uint val) {
        b[off]     = (byte)(val >> 24);
        b[off + 1] = (byte)(val >> 16);
        b[off + 2] = (byte)(val >> 8);
        b[off + 3] = (byte)val;
    }

    static ushort Sum16(byte[] b, int offset, int count) {
        uint s = 0;
        for (int i = 0; i < count; i++) s = (s + b[offset + i]) & 0xFFFF;
        return (ushort)s;
    }

    static string Sha256Hex(byte[] b, int offset, int count) {
        using (var sha = SHA256.Create()) {
            byte[] h = sha.ComputeHash(b, offset, count);
            return BitConverter.ToString(h).Replace("-", "").ToLowerInvariant();
        }
    }

    static int ParseUpdaterVersion(string id18) {
        Require(id18.Length == 18 && id18.StartsWith("M-C5500GGZA-") && id18[16] == '.', "Invalid 18-char version format");
        return (id18[12] * 10000 + id18[13] * 1000 + id18[14] * 100 + id18[15] * 10 + id18[17]) - ('0' * 11111);
    }

    static void ValidateContainer(byte[] b, byte[] stockRef) {
        byte[] magic = Encoding.ASCII.GetBytes("\x7fNVTSC_IMG\n");
        for (int i = 0; i < magic.Length; i++) Require(b[i] == magic[i], "Bad NVTSC_IMG magic");

        int cur = 0x20, idx = 0;
        while (cur < b.Length) {
            uint len = ReadU32BE(b, cur + 4);
            uint chk = ReadU32BE(b, cur + 8);
            uint tag = ReadU32BE(b, cur + 12);
            Require(tag == 0x04000000, "Bad record tag at record " + idx);
            for (int r = 16; r < 32; r++) Require(b[cur + r] == 0, "Non-zero reserved header byte at record " + idx);

            int pay = cur + 0x20;
            ushort calc = Sum16(b, pay, (int)len);
            if (chk != 0xFFFFFFFF) {
                Require(chk == calc, string.Format("Record {0} checksum mismatch: hdr=0x{1:X8} calc=0x{2:X4}", idx, chk, calc));
            }
            if (stockRef != null && idx != 5 && idx != 6) {
                string h1 = Sha256Hex(stockRef, cur, (int)len + 0x20);
                string h2 = Sha256Hex(b, cur, (int)len + 0x20);
                Require(h1 == h2, "Record " + idx + " unexpectedly modified!");
            }
            cur = pay + (int)len;
            idx++;
        }
        Require(cur == b.Length && idx == 10, "Expected exactly 10 records covering entire file");
    }

    static void Main(string[] args) {
        string stockPath = args.Length >= 1 ? args[0] : "M-C5500GGZA-1008.3[C145].img";
        string outDir    = args.Length >= 2 ? args[1] : ".";

        if (!File.Exists(stockPath)) {
            Console.Error.WriteLine("Stock firmware file not found: " + stockPath);
            Console.Error.WriteLine("Usage: BuildNoStandbyLed.exe <path-to-M-C5500GGZA-1008.3[C145].img> [output-dir]");
            Environment.Exit(1);
        }

        byte[] stock = File.ReadAllBytes(stockPath);
        Require(stock.Length == EXPECTED_SIZE, "Unexpected stock size");
        Require(Sha256Hex(stock, 0, stock.Length) == EXPECTED_STOCK_SHA256, "Stock SHA-256 mismatch");
        Require(Sum16(stock, 0, stock.Length) == EXPECTED_STOCK_SUM16, "Stock sum16 mismatch");
        ValidateContainer(stock, null);

        Require(ReadU32BE(stock, OFF_LED_TOGGLE_BRANCH) == INSN_LED_TOGGLE_ORIG, "Unexpected instruction at OFF_LED_TOGGLE_BRANCH");
        Require(ReadU32BE(stock, OFF_SET_IND_MAIN) == INSN_SET_IND_ORIG, "Unexpected instruction at OFF_SET_IND_MAIN");
        Require(ReadU32BE(stock, OFF_SET_IND_DBG)  == INSN_SET_IND_ORIG, "Unexpected instruction at OFF_SET_IND_DBG");
        Require(Encoding.ASCII.GetString(stock, OFF_VERSION_STR, 18) == ORIG_VER_STR && stock[OFF_VERSION_STR + 18] == 0, "Unexpected version string");

        byte[] patched = (byte[])stock.Clone();
        WriteU32BE(patched, OFF_LED_TOGGLE_BRANCH, INSN_LED_TOGGLE_NEW);
        WriteU32BE(patched, OFF_SET_IND_MAIN, INSN_SET_IND_NEW);
        WriteU32BE(patched, OFF_SET_IND_DBG,  INSN_SET_IND_NEW);
        byte[] newVerBytes = Encoding.ASCII.GetBytes(NEW_VER_STR);
        Array.Copy(newVerBytes, 0, patched, OFF_VERSION_STR, newVerBytes.Length);

        ValidateContainer(patched, stock);

        var diffs = new List<int>();
        for (int i = 0; i < stock.Length; i++) {
            if (stock[i] != patched[i]) diffs.Add(i);
        }
        Require(diffs.Count == 6, "Expected exactly 6 changed bytes, got " + diffs.Count);

        for (int i = 0x21DD00; i < 0x3196C0 - 256; i++) {
            if (patched[i] == 0x00 && patched[i+1] == 0xFF && patched[i+2] == 0xFF && patched[i+3] == 0xFF &&
                patched[i+4] == 0xFF && patched[i+5] == 0xFF && patched[i+6] == 0xFF && patched[i+7] == 0x00 &&
                patched[i+8] == 0x4C && patched[i+9] == 0x2D) {
                for (int k = 0; k < 256; k++) Require(patched[i + k] == stock[i + k], "EDID modified!");
            }
        }

        int vOld = ParseUpdaterVersion(ORIG_VER_STR);
        int vNew = ParseUpdaterVersion(Encoding.ASCII.GetString(patched, OFF_VERSION_STR, 18));
        Require(vOld == 10083 && vNew == 10084 && vNew > vOld, "Updater version comparison check failed");

        ushort outSum16 = Sum16(patched, 0, patched.Length);
        string outSha256 = Sha256Hex(patched, 0, patched.Length);
        string outName = string.Format("{0}[{1:X4}].img", NEW_VER_STR, outSum16);

        Directory.CreateDirectory(outDir);
        string outPath = Path.Combine(outDir, outName);
        File.WriteAllBytes(outPath, patched);

        Console.WriteLine("=== PATCH BUILD & VERIFICATION SUCCEEDED ===");
        Console.WriteLine("Patched file : " + outPath);
        Console.WriteLine("Patched size : " + patched.Length + " bytes");
        Console.WriteLine("Patched SHA  : " + outSha256);
        Console.WriteLine(string.Format("Patched sum16: 0x{0:X4}", outSum16));
        Console.WriteLine("Changed bytes (" + diffs.Count + " total):");
        foreach (int off in diffs) {
            Console.WriteLine(string.Format("  file 0x{0:X6}: 0x{1:X2} -> 0x{2:X2}", off, stock[off], patched[off]));
        }
    }
}
