using System.Text.Json;
using System.Text.Json.Serialization;
using System.Globalization;

namespace GBFR.EST.ColorStudio.Core;

public sealed class ProfileDocument
{
    public int SchemaVersion { get; set; } = 2;
    public GameBuildInfo GameBuild { get; set; } = new();
    public List<CharacterColorProfile> Characters { get; set; } = [];
    public List<EffectProfile> Profiles { get; set; } = [];

    public static ProfileDocument Load(string path) =>
        JsonSerializer.Deserialize<ProfileDocument>(File.ReadAllText(path), JsonOptions)
        ?? new ProfileDocument();

    public void Save(string path)
    {
        string fullPath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporaryPath = fullPath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(temporaryPath, fullPath, true);
    }

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };
}

public sealed class GameBuildInfo
{
    public string ExecutableSha256 { get; set; } = "f827f3c13caa90b290fab2fe7e28165a80448fde0a3f7a96d79dac6b8343ff2a";
    public string HookRva { get; set; } = "0x2387D70";
}

public sealed class CharacterColorProfile
{
    public string Name { get; set; } = "Character VFX Colors";
    public string Author { get; set; } = "";
    public string Description { get; set; } = "";
    public string CharacterCode { get; set; } = "PL2600";
    public int ObjectId { get; set; } = 0x12600;
    public string ActivePaletteId { get; set; } = "default";
    public List<ColorTarget> Targets { get; set; } = [];
    public List<WeaponSource> PlausibleWeapons { get; set; } = [];
    public List<ColorPalette> Palettes { get; set; } = [new(){Id="default",Name="Default"}];
    public override string ToString()=>Name;
}

public sealed class WeaponSource
{
    public int ObjectId { get; set; }
    public string Label { get; set; } = "Plausible weapon";
    public bool Confirmed { get; set; }
    public List<int> ObservedEffectIds { get; set; } = [];
    public List<string> ObservedCaptures { get; set; } = [];
    [JsonIgnore] public string Code=>WeaponCatalog.TryFromRuntimeObjectId(ObjectId,out var weapon)?weapon.Code:$"Aux 0x{ObjectId:X}";
    public override string ToString()=>$"{Code} — {Label}{(Confirmed?"  ✓":"  ?")}";
}

public sealed class ColorTarget
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Label { get; set; } = "Unidentified RGB layer";
    public long VtableRva { get; set; }
    public int? OwnerObjectId { get; set; }
    public bool Enabled { get; set; }
    public TargetSafety Safety { get; set; } = TargetSafety.Untested;
    public List<int> ObservedEffectIds { get; set; } = [];
    public List<string> ObservedCaptures { get; set; } = [];
    public string Notes { get; set; } = "";
    [JsonIgnore] public string VtableHex=>$"0x{VtableRva:X}";
    [JsonIgnore] public string ObservedEffects=>string.Join(", ",ObservedEffectIds.Order());
}

public sealed class ColorPalette
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New Palette";
    public Dictionary<string,string> Colors { get; set; } = [];
    public override string ToString()=>Name;
}

public enum TargetSafety { Untested, Confirmed, Unsafe }

public sealed class EffectProfile
{
    public string Name { get; set; } = "New profile";
    public bool Enabled { get; set; } = true;
    public string CharacterCode { get; set; } = "PL2700";
    public int ObjectId { get; set; } = 0x12700;
    public int? EffectId { get; set; }
    public long? VtableRva { get; set; }
    public bool LogObservations { get; set; } = true;
    public bool ApplyColor { get; set; } = true;
    public ColorMode ColorMode { get; set; } = ColorMode.SingleColor;
    public string PrimaryColor { get; set; } = "#6B0FFF";
    public string SecondaryColor { get; set; } = "#FF9414";
    public float LowSaturation { get; set; } = 0.08f;
    public float HighSaturation { get; set; } = 0.35f;
    public IntensityMode IntensityMode { get; set; } = IntensityMode.PreservePeak;
    public float IntensityScale { get; set; } = 1.0f;
    public float MixStrength { get; set; } = 1.0f;
    public float MinimumPeak { get; set; } = 0.0f;
    public float MaximumPeak { get; set; } = 100000.0f;
    public float PeakFeather { get; set; } = 0.0f;
    public float MinimumLuminance { get; set; } = 0.0f;
    public float MaximumLuminance { get; set; } = 100000.0f;
    public float LuminanceFeather { get; set; } = 0.0f;
    public float MinimumNativeSaturation { get; set; } = 0.0f;
    public float MaximumNativeSaturation { get; set; } = 1.0f;
    public float SaturationFeather { get; set; } = 0.0f;
    public float HighlightProtectionStart { get; set; } = 100000.0f;
    public float HighlightProtectionEnd { get; set; } = 100000.0f;
    public float GradientLuminanceLow { get; set; } = 0.0f;
    public float GradientLuminanceHigh { get; set; } = 1.0f;
}

public enum ColorMode { SingleColor, SaturationBlend, NativeColor, LuminanceGradient }
public enum IntensityMode { PreservePeak, ScalePeak, FixedPeak }

public sealed class RuntimeStatus
{
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string State { get; set; } = "Unknown";
    public int ActiveProfiles { get; set; }
    public string Message { get; set; } = "The Reloaded mod has not reported status yet.";
}

public sealed class ObservationDocument
{
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public List<EffectObservation> Effects { get; set; } = [];
}

public sealed class EffectObservation
{
    public int ObjectId { get; set; }
    public int EffectId { get; set; }
    public int Samples { get; set; }
    public float MinimumPeak { get; set; }
    public float MaximumPeak { get; set; }
    public float MinimumLuminance { get; set; }
    public float MaximumLuminance { get; set; }
    [JsonIgnore] public string ObjectHex => $"0x{ObjectId:X}";
    [JsonIgnore] public string EffectHex => $"0x{EffectId:X}";
    [JsonIgnore] public string PeakRange => $"{MinimumPeak:0.####} .. {MaximumPeak:0.####}";
    [JsonIgnore] public string LuminanceRange => $"{MinimumLuminance:0.####} .. {MaximumLuminance:0.####}";
}

public sealed class DiscoveryControl
{
    public string Command { get; set; } = "Stop";
    public long Nonce { get; set; } = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    public int? ObjectId { get; set; } = 0x12600;
    public bool Global { get; set; }
    public List<int> OwnerObjectIds { get; set; } = [];
    // Debug-only: retain every active owner during this capture so Reloaded can reveal
    // non-WP sources such as summons, copied emitters, and engine-owned effect systems.
    public bool RawOwnerProbe { get; set; }
}

public sealed class DiscoveryDocument
{
    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string State { get; set; } = "Off";
    public int? ScopedObjectId { get; set; }
    public List<DiscoveryFinding> Findings { get; set; } = [];
}

public sealed class DiscoveryFinding
{
    public int ObjectId { get; set; }
    public int EffectId { get; set; }
    public long VtableRva { get; set; }
    public int BaselineSamples { get; set; }
    public int CaptureSamples { get; set; }
    public double FirstSeenMilliseconds { get; set; }
    public double LastSeenMilliseconds { get; set; }
    public float MinimumPeak { get; set; }
    public float MaximumPeak { get; set; }
    public float MinimumLuminance { get; set; }
    public float MaximumLuminance { get; set; }
    [JsonIgnore] public string ObjectHex => $"0x{ObjectId:X}";
    [JsonIgnore] public string EffectHex => $"0x{EffectId:X}";
    [JsonIgnore] public string VtableHex => $"0x{VtableRva:X}";
    [JsonIgnore] public string ActiveWindow => $"{FirstSeenMilliseconds:0} .. {LastSeenMilliseconds:0} ms";
    [JsonIgnore] public string PeakRange => $"{MinimumPeak:0.####} .. {MaximumPeak:0.####}";
    [JsonIgnore] public string LuminanceRange => $"{MinimumLuminance:0.####} .. {MaximumLuminance:0.####}";
}

public sealed class DebugCaptureDocument
{
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public string HookRva { get; set; } = "";
    public string GameExecutableSha256 { get; set; } = "";
    public ProfileDocument Profiles { get; set; } = new();
    public DiscoveryDocument Discovery { get; set; } = new();
}

public readonly record struct CharacterEntry(string Code, string Name)
{
    public int ObjectId => 0x10000 + int.Parse(Code.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
    public override string ToString() => $"{Code} — {Name}";
}

public static class CharacterCatalog
{
    public static readonly CharacterEntry[] Entries =
    [
        new("PL0000", "Gran (Rebel)"), new("PL0001", "Gran (original)"),
        new("PL0100", "Djeeta (Rebel)"), new("PL0101", "Djeeta (original)"),
        new("PL0200", "Katalina"), new("PL0300", "Rackam"), new("PL0400", "Io"),
        new("PL0500", "Eugen"), new("PL0600", "Rosetta"), new("PL0700", "Ferry"),
        new("PL0800", "Lancelot"), new("PL0900", "Vane"), new("PL1000", "Percival"),
        new("PL1100", "Siegfried"), new("PL1101", "Siegfried (Open Helmet)"),
        new("PL1102", "Siegfried (Closed Helmet)"), new("PL1200", "Charlotta"),
        new("PL1300", "Yodarha"), new("PL1400", "Narmaya"), new("PL1500", "Ghandagoza"),
        new("PL1600", "Zeta"), new("PL1700", "Vaseraga"), new("PL1800", "Cagliostro"),
        new("PL1900", "Id"), new("PL2000", "Id (Transformation)"),
        new("PL2100", "Sandalphon"), new("PL2200", "Seofon"), new("PL2300", "Tweyen"),
        new("PL2400", "Gallanza"), new("PL2500", "Maglielle"), new("PL2600", "Beatrix"),
        new("PL2700", "Eustace"), new("PL2800", "Fraux"), new("PL2900", "Fediel")
    ];
}

public readonly record struct WeaponEntry(string Code)
{
    public int RuntimeObjectId=>0x30000+int.Parse(Code.AsSpan(2),NumberStyles.HexNumber,CultureInfo.InvariantCulture);
    public override string ToString()=>Code.ToUpperInvariant();
}

public static class WeaponCatalog
{
    // Generated from debug/archive_files_ord_chunk.txt entries under effect/savedata/wpXXXX/*.est.
    private const string EstWeaponCodes="wp0000 wp0001 wp0002 wp0003 wp0004 wp0005 wp0010 wp0100 wp0200 wp0201 wp0202 wp0205 wp0290 wp0300 wp0301 wp0302 wp0303 wp0305 wp0400 wp0401 wp0402 wp0403 wp0404 wp0405 wp0500 wp0501 wp0502 wp0503 wp0504 wp0505 wp0600 wp0601 wp0602 wp0603 wp0604 wp0605 wp0690 wp0700 wp0701 wp0702 wp0703 wp0704 wp0705 wp0790 wp0791 wp0792 wp0793 wp0794 wp0800 wp0801 wp0802 wp0803 wp0804 wp0805 wp0900 wp0901 wp0902 wp0903 wp0904 wp0905 wp1000 wp1001 wp1002 wp1003 wp1004 wp1005 wp1100 wp1101 wp1102 wp1103 wp1104 wp1105 wp1200 wp1201 wp1202 wp1203 wp1204 wp1205 wp1300 wp1301 wp1302 wp1303 wp1304 wp1305 wp1400 wp1401 wp1402 wp1403 wp1404 wp1405 wp1500 wp1501 wp1502 wp1503 wp1504 wp1505 wp1600 wp1601 wp1602 wp1603 wp1604 wp1605 wp1700 wp1701 wp1702 wp1703 wp1704 wp1705 wp1800 wp1801 wp1802 wp1803 wp1804 wp1805 wp1890 wp1900 wp1901 wp1902 wp1903 wp1904 wp1905 wp2100 wp2106 wp2200 wp2203 wp2205 wp2206 wp2290 wp2291 wp2300 wp2303 wp2305 wp2306 wp2400 wp2402 wp2403 wp2405 wp2500 wp2502 wp2503 wp2505 wp2570 wp2600 wp2601 wp2602 wp2603 wp2604 wp2605 wp2700 wp2701 wp2702 wp2703 wp2704 wp2705 wp2800 wp2802 wp2803 wp2805 wp2900 wp2902 wp2903 wp2905";
    public static readonly WeaponEntry[] Entries=EstWeaponCodes.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(x=>new WeaponEntry(x.ToUpperInvariant())).ToArray();
    public static IEnumerable<WeaponEntry> ForCharacter(string characterCode){string prefix=characterCode.Length>=4?characterCode.Substring(2,2):"";return Entries.Where(x=>x.Code.AsSpan(2,2).Equals(prefix,StringComparison.OrdinalIgnoreCase));}
    public static bool TryFromRuntimeObjectId(int objectId,out WeaponEntry weapon){foreach(var entry in Entries)if(entry.RuntimeObjectId==objectId){weapon=entry;return true;}weapon=default;return false;}
}
