using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using GBFR.EST.ColorStudio.Core;
using Reloaded.Hooks.Definitions;
using Reloaded.Mod.Interfaces;
using Reloaded.Mod.Interfaces.Internal;
using IReloadedHooks = Reloaded.Hooks.ReloadedII.Interfaces.IReloadedHooks;

namespace GBFR.EST.ColorStudio.Mod;

public sealed unsafe class Startup : IMod
{
    private const long ColorUpdateRva = 0x2387D70;
    private const int StateOffset = 0x3E0, RecordOffset = 0x20;
    private const int ObjectIdOffset = 0x04, EffectIdOffset = 0x10, ColorOffset = 0x1E0;
    private static readonly byte[] Signature = [0x56,0x57,0x53,0x48,0x83,0xEC,0x30,0xC5,0xF8,0x29,0x74,0x24,0x20,0x48,0x89,0xCE,0x48,0x8B,0x99,0xD0,0x03,0x00,0x00];

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int ColorUpdateDelegate(nint instance);
    private IHook<ColorUpdateDelegate>? _hook;
    private ILogger? _logger;
    private ProfileSnapshot _profiles = ProfileSnapshot.Empty;
    private FileSystemWatcher? _profileWatcher;
    private System.Threading.Timer? _reloadTimer;
    private System.Threading.Timer? _observationTimer;
    private string _profilePath = "";
    private string _modId = "";
    private nint _moduleBase;
    private ObservationSlot[] _observations = CreateObservationSlots();
    private const int ObservationCapacity = 2048;
    private const long EmptyObservationKey = long.MinValue;
    private DiscoverySlot[] _discovery = CreateDiscoverySlots();
    private const int DiscoveryCapacity = 4096;
    private int _discoveryState;
    private long _captureStartedTicks;
    private long _lastDiscoveryNonce;
    private int _discoveryObjectId = -1;
    private int[] _discoveryOwnerIds = [];
    private int _rawOwnerProbe;
    private int _discoveryDirty;
    private long _lastDiscoveryFlushTicks;

    public void StartEx(IModLoaderV1 loaderApi, IModConfigV1 modConfig)
    {
        var loader = (IModLoader)loaderApi; var config = (IModConfig)modConfig;
        _logger = (ILogger)loader.GetLogger();
        _modId = config.ModId;
        _profilePath = Path.Combine(loader.GetDirectoryForModId(config.ModId), "profiles.json");
        if(!TryLoadProfiles(out var initialProfiles)){initialProfiles=ProfileSnapshot.Empty;Log(config.ModId,"Starting with an empty color snapshot; the game will run natively until a valid profile is saved.");}
        Volatile.Write(ref _profiles, initialProfiles);
        var controller = loader.GetController<IReloadedHooks>();
        if (controller is null || !controller.TryGetTarget(out var hooks) || hooks is null) { Log(config.ModId, "Reloaded.Hooks is unavailable."); return; }
        _moduleBase = Process.GetCurrentProcess().MainModule?.BaseAddress ?? 0;
        nint target = _moduleBase + (nint)ColorUpdateRva;
        if (_moduleBase == 0 || !Matches(target)) { Log(config.ModId, $"Signature mismatch at RVA 0x{ColorUpdateRva:X}; no hook applied."); return; }
        _hook = hooks.CreateHook<ColorUpdateDelegate>(ColorUpdate, (long)target).Activate();
        StartProfileWatcher();
        _observationTimer = new System.Threading.Timer(_ => FlushObservations(), null, 1000, 1000);
        Log(config.ModId, $"Active with {initialProfiles.Count} color profile(s). Saving profiles.json reloads validated settings without replacing the DLL.");
        WriteRuntimeStatus("Active", initialProfiles.Count, "Reloaded loaded the mod and the current profile snapshot.");
    }

    private bool TryLoadProfiles(out ProfileSnapshot snapshot)
    {
        snapshot = ProfileSnapshot.Empty;
        try
        {
            if(!File.Exists(_profilePath)){Log(_modId,"profiles.json was not found; using an empty color snapshot.");snapshot=ProfileSnapshot.Empty;return true;}
            Dictionary<long, CompiledProfile> exact = [];
            Dictionary<RuntimeSelector, CompiledProfile> runtimeType = [];
            Dictionary<ObjectRuntimeSelector,CompiledProfile> ownerRuntimeType=[];
            Dictionary<int, CompiledProfile> ownerWide = [];
            ProfileDocument document=ProfileDocument.Load(_profilePath);
            if(document.Characters.Count>0)
            {
                foreach(var character in document.Characters)
                {
                    ColorPalette? palette=character.Palettes.FirstOrDefault(x=>x.Id==character.ActivePaletteId)??character.Palettes.FirstOrDefault();if(palette is null)continue;
                    foreach(var target in character.Targets.Where(x=>x.Enabled&&x.Safety!=TargetSafety.Unsafe))
                    {
                        if(!palette.Colors.TryGetValue(target.Id,out string? color))continue;
                        var probe=new EffectProfile{ObjectId=character.ObjectId,VtableRva=target.VtableRva,PrimaryColor=color,SecondaryColor=color,ColorMode=ColorMode.SingleColor,IntensityMode=IntensityMode.PreservePeak,MixStrength=1};
                        ownerRuntimeType[new ObjectRuntimeSelector(target.OwnerObjectId??character.ObjectId,target.VtableRva)]=CompiledProfile.Create(probe);
                    }
                }
            }
            else foreach (var profile in document.Profiles.Where(p => p.Enabled))
            {
                var compiled = CompiledProfile.Create(profile);
                if(profile.EffectId is int effectId&&profile.VtableRva is long vtableRva)runtimeType[new RuntimeSelector(profile.ObjectId,effectId,vtableRva)]=compiled;
                else if(profile.VtableRva is long ownerVtableRva)ownerRuntimeType[new ObjectRuntimeSelector(profile.ObjectId,ownerVtableRva)]=compiled;
                else if (profile.EffectId is int effectIdOnly) exact[((long)profile.ObjectId << 32) | (uint)effectIdOnly] = compiled;
                else ownerWide[profile.ObjectId] = compiled;
            }
            snapshot = new ProfileSnapshot(runtimeType,ownerRuntimeType,exact, ownerWide);
            return true;
        }
        catch (Exception ex) { Log(_modId, $"Could not load profiles.json; keeping the last valid settings: {ex.Message}"); return false; }
    }

    private void StartProfileWatcher()
    {
        _reloadTimer = new System.Threading.Timer(_ => ReloadProfiles(), null, Timeout.Infinite, Timeout.Infinite);
        _profileWatcher = new FileSystemWatcher(Path.GetDirectoryName(_profilePath)!, Path.GetFileName(_profilePath))
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        _profileWatcher.Changed += QueueReload;
        _profileWatcher.Created += QueueReload;
        _profileWatcher.Renamed += (_, _) => QueueReload(null, EventArgs.Empty);
    }

    private void QueueReload(object? sender, EventArgs args) => _reloadTimer?.Change(250, Timeout.Infinite);

    private void ReloadProfiles()
    {
        if (!TryLoadProfiles(out var profiles)) return;
        Volatile.Write(ref _profiles, profiles);
        Volatile.Write(ref _observations, CreateObservationSlots());
        Log(_modId, $"Hot-loaded {profiles.Count} validated color profile(s).");
        WriteRuntimeStatus("Applied", profiles.Count, "The live profile snapshot was replaced successfully.");
    }

    private void WriteRuntimeStatus(string state, int activeProfiles, string message)
    {
        try
        {
            string path = Path.Combine(Path.GetDirectoryName(_profilePath)!, "runtime-status.json");
            string temporaryPath = path + ".tmp";
            var status = new RuntimeStatus { State = state, ActiveProfiles = activeProfiles, Message = message };
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(status, ProfileDocument.JsonOptions));
            File.Move(temporaryPath, path, true);
        }
        catch (Exception ex) { Log(_modId, $"Could not update GUI status: {ex.Message}"); }
    }

    private int ColorUpdate(nint instance)
    {
        int result = _hook!.OriginalFunction(instance);
        if (result == 0 || instance == 0) return result;
        nint state = *(nint*)(instance + StateOffset); if (state == 0) return result;
        nint record = *(nint*)(state + RecordOffset); if (record == 0) return result;
        int objectId = *(int*)(record + ObjectIdOffset), effectId = *(int*)(record + EffectIdOffset);
        if(Volatile.Read(ref _discoveryState)!=0)RecordDiscovery(instance,objectId,effectId,(float*)(instance+ColorOffset));
        ProfileSnapshot profiles = Volatile.Read(ref _profiles);
        long vtableRva=*(nint*)instance-_moduleBase;
        bool selectedMatch=profiles.RuntimeType.TryGetValue(new RuntimeSelector(objectId,effectId,vtableRva),out var profile);
        if(!selectedMatch)selectedMatch=profiles.OwnerRuntimeType.TryGetValue(new ObjectRuntimeSelector(objectId,vtableRva),out profile);
        if(!selectedMatch)selectedMatch=profiles.Exact.TryGetValue(((long)objectId << 32) | (uint)effectId,out profile);
        if (!selectedMatch && !profiles.OwnerWide.TryGetValue(objectId, out profile)) return result;
        if (!selectedMatch && profile.LogObservations) RecordObservation(objectId, effectId, (float*)(instance + ColorOffset));
        if (profile.ApplyColor) profile.Apply((float*)(instance + ColorOffset));
        return result;
    }

    private static bool Matches(nint address) { if (address == 0) return false; for (int i=0;i<Signature.Length;i++) if (*((byte*)address+i)!=Signature[i]) return false; return true; }
    private void Log(string id, string message) => _logger?.WriteLine($"[{id}] {message}");
    public void Suspend()=>_hook?.Disable(); public void Resume()=>_hook?.Enable(); public void Unload(){} public bool CanUnload()=>false; public bool CanSuspend()=>true;
    public Action Disposing => () => { _profileWatcher?.Dispose(); _reloadTimer?.Dispose(); _observationTimer?.Dispose(); _hook?.Disable(); };

    private void RecordObservation(int objectId, int effectId, float* color)
    {
        float r=color[0],g=color[1],b=color[2];
        if(!float.IsFinite(r)||!float.IsFinite(g)||!float.IsFinite(b)||r<0||g<0||b<0)return;
        float peak=MathF.Max(r,MathF.Max(g,b));
        float luminance=0.2126f*r+0.7152f*g+0.0722f*b;
        long key=((long)objectId<<32)|(uint)effectId;
        ObservationSlot[] slots=Volatile.Read(ref _observations);
        int start=(int)(((uint)(key^(key>>32))*2654435761u)&(ObservationCapacity-1));
        for(int probe=0;probe<slots.Length;probe++)
        {
            ObservationSlot slot=slots[(start+probe)%slots.Length];
            long existing=Volatile.Read(ref slot.Key);
            if(existing!=key&&existing!=EmptyObservationKey)continue;
            if(existing==EmptyObservationKey&&Interlocked.CompareExchange(ref slot.Key,key,EmptyObservationKey)!=EmptyObservationKey&&Volatile.Read(ref slot.Key)!=key)continue;
            AtomicMin(ref slot.MinPeakBits,peak); AtomicMax(ref slot.MaxPeakBits,peak);
            AtomicMin(ref slot.MinLuminanceBits,luminance); AtomicMax(ref slot.MaxLuminanceBits,luminance);
            Interlocked.Increment(ref slot.Samples); return;
        }
    }

    private void FlushObservations()
    {
        PollDiscoveryControl();
        string resetRequest=Path.Combine(Path.GetDirectoryName(_profilePath)!,"observations-reset.request");
        if(File.Exists(resetRequest))
        {
            Volatile.Write(ref _observations,CreateObservationSlots());
            File.Delete(resetRequest);
            WriteObservationSnapshot([]);
            Log(_modId,"Effect Debugger observations cleared.");
            return;
        }
        List<EffectObservation> effects=[];
        foreach(ObservationSlot slot in Volatile.Read(ref _observations))
        {
            long key=Volatile.Read(ref slot.Key); if(key==EmptyObservationKey)continue;
            int samples=Volatile.Read(ref slot.Samples);
            int objectId=(int)(key>>32),effectId=(int)key;
            var effect=new EffectObservation{ObjectId=objectId,EffectId=effectId,Samples=samples,MinimumPeak=ReadFloat(slot.MinPeakBits),MaximumPeak=ReadFloat(slot.MaxPeakBits),MinimumLuminance=ReadFloat(slot.MinLuminanceBits),MaximumLuminance=ReadFloat(slot.MaxLuminanceBits)};
            effects.Add(effect);
            if(samples==Volatile.Read(ref slot.ReportedSamples))continue;
            Volatile.Write(ref slot.ReportedSamples,samples);
            _logger?.WriteLine($"[{_modId}:Inspector] object=0x{objectId:X} effect={effectId} (0x{effectId:X}) samples={samples} peak={effect.PeakRange} luminance={effect.LuminanceRange}");
        }
        if(effects.Count>0)WriteObservationSnapshot(effects);
    }

    private void PollDiscoveryControl()
    {
        string directory=Path.GetDirectoryName(_profilePath)!;
        string controlPath=Path.Combine(directory,"discovery-control.json");
        if(File.Exists(controlPath))
        {
            try
            {
                var control=JsonSerializer.Deserialize<DiscoveryControl>(File.ReadAllText(controlPath),ProfileDocument.JsonOptions);
                if(control is not null&&control.Nonce!=_lastDiscoveryNonce)
                {
                    _lastDiscoveryNonce=control.Nonce;
                    switch(control.Command)
                    {
                        case "Start":
                            int[] owners=control.OwnerObjectIds.Append(control.ObjectId??0x12600).Distinct().Order().ToArray();
                            Volatile.Write(ref _discoveryOwnerIds,owners);Volatile.Write(ref _rawOwnerProbe,control.RawOwnerProbe?1:0);_discoveryObjectId=control.ObjectId??0x12600;Volatile.Write(ref _discovery,CreateDiscoverySlots());Volatile.Write(ref _discoveryDirty,1);_captureStartedTicks=Stopwatch.GetTimestamp();Volatile.Write(ref _discoveryState,2);Log(_modId,control.RawOwnerProbe?$"Source probe started for 0x{_discoveryObjectId:X}: all active owners will be summarized in Reloaded when stopped.":$"Discovery capture started for character 0x{_discoveryObjectId:X} and {Math.Max(0,owners.Length-1)} catalogued weapon owner(s).");break;
                        case "Baseline":_discoveryObjectId=control.Global?-1:control.ObjectId??0x12600;Volatile.Write(ref _discovery,CreateDiscoverySlots());_captureStartedTicks=Stopwatch.GetTimestamp();Volatile.Write(ref _discoveryState,1);Log(_modId,_discoveryObjectId<0?"Global differential idle baseline started.":$"Discovery idle baseline started for object 0x{_discoveryObjectId:X}.");break;
                        case "Capture":_captureStartedTicks=Stopwatch.GetTimestamp();Volatile.Write(ref _discoveryState,2);Log(_modId,"Discovery skill capture started.");break;
                        case "Clear":Volatile.Write(ref _discoveryState,0);Volatile.Write(ref _discovery,CreateDiscoverySlots());Volatile.Write(ref _discoveryDirty,0);WriteDiscoverySnapshot("Off",[]);Log(_modId,"Discovery capture cleared.");break;
                        default:Volatile.Write(ref _discoveryState,0);WriteDebugCapture();FlushDiscovery(true);Log(_modId,"Discovery capture stopped; debug-capture.json and debug-capture.txt were updated.");break;
                    }
                }
            }
            catch(Exception ex){Log(_modId,$"Could not read discovery control: {ex.Message}");}
        }
        FlushDiscovery();
    }

    private void RecordDiscovery(nint instance,int objectId,int effectId,float* color)
    {
        int phase=Volatile.Read(ref _discoveryState);if(phase==0)return;
        int[] owners=Volatile.Read(ref _discoveryOwnerIds);if(Volatile.Read(ref _rawOwnerProbe)==0&&owners.Length>0&&Array.BinarySearch(owners,objectId)<0)return;
        float r=color[0],g=color[1],b=color[2];if(!float.IsFinite(r)||!float.IsFinite(g)||!float.IsFinite(b)||r<0||g<0||b<0)return;
        long vtableRva=*(nint*)instance-_moduleBase;ulong hash=(ulong)(uint)objectId*11400714819323198485UL^(ulong)(uint)effectId*14029467366897019727UL^(ulong)vtableRva;
        DiscoverySlot[] slots=Volatile.Read(ref _discovery);int start=(int)(hash&(DiscoveryCapacity-1));
        for(int probe=0;probe<slots.Length;probe++)
        {
            DiscoverySlot slot=slots[(start+probe)&(DiscoveryCapacity-1)];int claimed=Volatile.Read(ref slot.Claimed);
            if(claimed==0&&Interlocked.CompareExchange(ref slot.Claimed,1,0)==0){slot.ObjectId=objectId;slot.EffectId=effectId;slot.VtableRva=vtableRva;Volatile.Write(ref slot.Claimed,2);Volatile.Write(ref _discoveryDirty,1);claimed=2;}
            if(claimed!=2||slot.ObjectId!=objectId||slot.EffectId!=effectId||slot.VtableRva!=vtableRva)continue;
            if(phase==1)Interlocked.Increment(ref slot.BaselineSamples);else
            {
                int sample=Interlocked.Increment(ref slot.CaptureSamples);long elapsed=Stopwatch.GetTimestamp()-Volatile.Read(ref _captureStartedTicks);if(sample==1)Volatile.Write(ref slot.FirstTicks,elapsed);Volatile.Write(ref slot.LastTicks,elapsed);
                float peak=MathF.Max(r,MathF.Max(g,b)),lum=0.2126f*r+0.7152f*g+0.0722f*b;AtomicMin(ref slot.MinPeakBits,peak);AtomicMax(ref slot.MaxPeakBits,peak);AtomicMin(ref slot.MinLuminanceBits,lum);AtomicMax(ref slot.MaxLuminanceBits,lum);
            }
            return;
        }
    }

    private void FlushDiscovery(bool force=false)
    {
        long now=Stopwatch.GetTimestamp();if(!force&&(Volatile.Read(ref _discoveryDirty)==0||now-Volatile.Read(ref _lastDiscoveryFlushTicks)<Stopwatch.Frequency*2))return;Volatile.Write(ref _discoveryDirty,0);Volatile.Write(ref _lastDiscoveryFlushTicks,now);
        List<DiscoveryFinding> findings=[];
        foreach(DiscoverySlot slot in Volatile.Read(ref _discovery))
        {
            if(Volatile.Read(ref slot.Claimed)!=2)continue;int capture=Volatile.Read(ref slot.CaptureSamples);if(capture==0)continue;
            findings.Add(new DiscoveryFinding{ObjectId=slot.ObjectId,EffectId=slot.EffectId,VtableRva=slot.VtableRva,BaselineSamples=Volatile.Read(ref slot.BaselineSamples),CaptureSamples=capture,FirstSeenMilliseconds=TicksToMilliseconds(Volatile.Read(ref slot.FirstTicks)),LastSeenMilliseconds=TicksToMilliseconds(Volatile.Read(ref slot.LastTicks)),MinimumPeak=ReadFloat(slot.MinPeakBits),MaximumPeak=ReadFloat(slot.MaxPeakBits),MinimumLuminance=ReadFloat(slot.MinLuminanceBits),MaximumLuminance=ReadFloat(slot.MaxLuminanceBits)});
        }
        WriteDiscoverySnapshot(Volatile.Read(ref _discoveryState) switch{1=>"Baseline",2=>"Capturing",_=>"Stopped"},findings.OrderBy(x=>x.BaselineSamples>0).ThenByDescending(x=>x.CaptureSamples).ToList());
    }

    private void WriteDiscoverySnapshot(string state,List<DiscoveryFinding> findings)
    {
        try{string path=Path.Combine(Path.GetDirectoryName(_profilePath)!,"discovery.json"),temporary=path+".tmp";File.WriteAllText(temporary,JsonSerializer.Serialize(new DiscoveryDocument{State=state,ScopedObjectId=_discoveryObjectId>=0?_discoveryObjectId:null,Findings=findings},ProfileDocument.JsonOptions));File.Move(temporary,path,true);}
        catch(Exception ex){Log(_modId,$"Could not update Discovery Capture: {ex.Message}");}
    }
    private void WriteDebugCapture()
    {
        try
        {
            List<DiscoveryFinding> findings=CollectDiscoveryFindings();string directory=Path.GetDirectoryName(_profilePath)!;
            string executable=Process.GetCurrentProcess().MainModule?.FileName??"";string hash="";if(File.Exists(executable)){using var stream=File.OpenRead(executable);hash=Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();}
            var document=new DebugCaptureDocument{HookRva=$"0x{ColorUpdateRva:X}",GameExecutableSha256=hash,Profiles=ProfileDocument.Load(_profilePath),Discovery=new DiscoveryDocument{State="Stopped",ScopedObjectId=_discoveryObjectId>=0?_discoveryObjectId:null,Findings=findings}};
            WriteAtomic(Path.Combine(directory,"debug-capture.json"),JsonSerializer.Serialize(document,ProfileDocument.JsonOptions));
            var lines=new List<string>{$"GBFR EST Color Studio research capture — {document.CreatedUtc:O}",$"Game SHA-256: {hash}",$"Hook RVA: {document.HookRva}",$"Scope: {(_discoveryObjectId>=0?$"object 0x{_discoveryObjectId:X}":"global")}",$"Profiles: {document.Profiles.Profiles.Count}; unvalidated EST records: {findings.Count}","","These rows are runtime records observed at the hook, not proven visible emitters.","Ranked records (idle=0 first):"};
            lines.AddRange(findings.Take(100).Select(x=>$"object={x.ObjectHex} effect={x.EffectId} ({x.EffectHex}) vtable={x.VtableHex} idle={x.BaselineSamples} skill={x.CaptureSamples} time={x.ActiveWindow} rgbPeak={x.PeakRange}"));
            WriteAtomic(Path.Combine(directory,"debug-capture.txt"),string.Join(Environment.NewLine,lines));
            foreach(var owner in findings.GroupBy(x=>x.ObjectId).OrderByDescending(g=>g.Sum(x=>x.CaptureSamples)).Take(40))
            {
                int samples=owner.Sum(x=>x.CaptureSamples);int layers=owner.Select(x=>x.VtableRva).Distinct().Count();int effects=owner.Select(x=>x.EffectId).Distinct().Count();string known=WeaponCatalog.TryFromRuntimeObjectId(owner.Key,out var weapon)?$" ({weapon.Code})":owner.Key==_discoveryObjectId?" (selected PL)":"";
                _logger?.WriteLine($"[{_modId}:SourceProbe] owner=0x{owner.Key:X}{known} samples={samples} rgbLayers={layers} effects={effects}");
            }
            foreach(var finding in findings.Take(12))_logger?.WriteLine($"[{_modId}:Discovery] object={finding.ObjectHex} effect={finding.EffectId} ({finding.EffectHex}) vtable={finding.VtableHex} idle={finding.BaselineSamples} skill={finding.CaptureSamples} time={finding.ActiveWindow}");
        }
        catch(Exception ex){Log(_modId,$"Could not write debug capture bundle: {ex.Message}");}
    }
    private List<DiscoveryFinding> CollectDiscoveryFindings()
    {
        List<DiscoveryFinding> findings=[];foreach(DiscoverySlot slot in Volatile.Read(ref _discovery)){if(Volatile.Read(ref slot.Claimed)!=2)continue;int capture=Volatile.Read(ref slot.CaptureSamples);if(capture==0)continue;findings.Add(new DiscoveryFinding{ObjectId=slot.ObjectId,EffectId=slot.EffectId,VtableRva=slot.VtableRva,BaselineSamples=Volatile.Read(ref slot.BaselineSamples),CaptureSamples=capture,FirstSeenMilliseconds=TicksToMilliseconds(Volatile.Read(ref slot.FirstTicks)),LastSeenMilliseconds=TicksToMilliseconds(Volatile.Read(ref slot.LastTicks)),MinimumPeak=ReadFloat(slot.MinPeakBits),MaximumPeak=ReadFloat(slot.MaxPeakBits),MinimumLuminance=ReadFloat(slot.MinLuminanceBits),MaximumLuminance=ReadFloat(slot.MaxLuminanceBits)});}return findings.OrderBy(x=>x.BaselineSamples>0).ThenByDescending(x=>x.CaptureSamples).ToList();
    }
    private static void WriteAtomic(string path,string contents){string temporary=path+".tmp";File.WriteAllText(temporary,contents);File.Move(temporary,path,true);}
    private static double TicksToMilliseconds(long ticks)=>ticks*1000d/Stopwatch.Frequency;

    private void WriteObservationSnapshot(List<EffectObservation> effects)
    {
        try{string path=Path.Combine(Path.GetDirectoryName(_profilePath)!,"observations.json");string temporary=path+".tmp";File.WriteAllText(temporary,JsonSerializer.Serialize(new ObservationDocument{Effects=effects},ProfileDocument.JsonOptions));File.Move(temporary,path,true);}
        catch(Exception ex){Log(_modId,$"Could not update Effect Debugger: {ex.Message}");}
    }

    private static ObservationSlot[] CreateObservationSlots()=>Enumerable.Range(0,ObservationCapacity).Select(_=>new ObservationSlot()).ToArray();
    private static DiscoverySlot[] CreateDiscoverySlots()=>Enumerable.Range(0,DiscoveryCapacity).Select(_=>new DiscoverySlot()).ToArray();
    private static float ReadFloat(int bits)=>BitConverter.Int32BitsToSingle(Volatile.Read(ref bits));
    private static void AtomicMin(ref int location,float value){int next=BitConverter.SingleToInt32Bits(value);while(true){int current=Volatile.Read(ref location);if(BitConverter.Int32BitsToSingle(current)<=value)return;if(Interlocked.CompareExchange(ref location,next,current)==current)return;}}
    private static void AtomicMax(ref int location,float value){int next=BitConverter.SingleToInt32Bits(value);while(true){int current=Volatile.Read(ref location);if(BitConverter.Int32BitsToSingle(current)>=value)return;if(Interlocked.CompareExchange(ref location,next,current)==current)return;}}

    private sealed class ObservationSlot
    {
        public long Key=EmptyObservationKey;
        public int MinPeakBits=BitConverter.SingleToInt32Bits(float.PositiveInfinity),MaxPeakBits=BitConverter.SingleToInt32Bits(float.NegativeInfinity);
        public int MinLuminanceBits=BitConverter.SingleToInt32Bits(float.PositiveInfinity),MaxLuminanceBits=BitConverter.SingleToInt32Bits(float.NegativeInfinity);
        public int Samples,ReportedSamples;
    }
    private sealed class DiscoverySlot
    {
        public int Claimed,ObjectId,EffectId,BaselineSamples,CaptureSamples;public long VtableRva,FirstTicks,LastTicks;
        public int MinPeakBits=BitConverter.SingleToInt32Bits(float.PositiveInfinity),MaxPeakBits=BitConverter.SingleToInt32Bits(float.NegativeInfinity),MinLuminanceBits=BitConverter.SingleToInt32Bits(float.PositiveInfinity),MaxLuminanceBits=BitConverter.SingleToInt32Bits(float.NegativeInfinity);
    }

    private readonly record struct RuntimeSelector(int ObjectId,int EffectId,long VtableRva);
    private readonly record struct ObjectRuntimeSelector(int ObjectId,long VtableRva);
    private sealed record ProfileSnapshot(Dictionary<RuntimeSelector,CompiledProfile> RuntimeType,Dictionary<ObjectRuntimeSelector,CompiledProfile> OwnerRuntimeType,Dictionary<long, CompiledProfile> Exact, Dictionary<int, CompiledProfile> OwnerWide)
    {
        public static readonly ProfileSnapshot Empty = new([],[],[], []);
        public int Count => RuntimeType.Count+OwnerRuntimeType.Count+Exact.Count + OwnerWide.Count;
    }

    private readonly record struct CompiledProfile(ColorMode Mode, Rgb Primary, Rgb Secondary, float Low, float High, IntensityMode Intensity, float Scale, float Mix,
        float MinPeak, float MaxPeak, float PeakFeather, float MinLum, float MaxLum, float LumFeather, float MinSat, float MaxSat, float SatFeather,
        float HighlightStart, float HighlightEnd, float GradientLow, float GradientHigh,
        bool LogObservations, bool ApplyColor)
    {
        public static CompiledProfile Create(EffectProfile p) => new(p.ColorMode, Rgb.Parse(p.PrimaryColor), Rgb.Parse(p.SecondaryColor), p.LowSaturation, MathF.Max(p.HighSaturation,p.LowSaturation+0.0001f), p.IntensityMode, MathF.Max(0,p.IntensityScale), Math.Clamp(p.MixStrength,0,1),
            MathF.Max(0,p.MinimumPeak),MathF.Max(p.MaximumPeak,p.MinimumPeak),MathF.Max(0,p.PeakFeather),MathF.Max(0,p.MinimumLuminance),MathF.Max(p.MaximumLuminance,p.MinimumLuminance),MathF.Max(0,p.LuminanceFeather),
            Math.Clamp(p.MinimumNativeSaturation,0,1),Math.Clamp(p.MaximumNativeSaturation,Math.Clamp(p.MinimumNativeSaturation,0,1),1),MathF.Max(0,p.SaturationFeather),MathF.Max(0,p.HighlightProtectionStart),MathF.Max(p.HighlightProtectionEnd,p.HighlightProtectionStart),
            MathF.Max(0,p.GradientLuminanceLow),MathF.Max(p.GradientLuminanceHigh,p.GradientLuminanceLow+0.0001f),p.LogObservations,p.ApplyColor);
        public void Apply(float* color)
        {
            float r=color[0],g=color[1],b=color[2]; if(!float.IsFinite(r)||!float.IsFinite(g)||!float.IsFinite(b)) return;
            float peak=MathF.Max(r,MathF.Max(g,b)); if(peak<=0.0001f) return;
            const float mask=1;
            var target=Primary; float targetPeak=MathF.Max(target.R,MathF.Max(target.G,target.B));
            float outputPeak=peak; float factor=outputPeak/MathF.Max(targetPeak,0.0001f);
            color[0]=Lerp(r,target.R*factor,mask); color[1]=Lerp(g,target.G*factor,mask); color[2]=Lerp(b,target.B*factor,mask);
        }
        private static float RangeMask(float value,float minimum,float maximum,float feather){if(value<minimum-feather||value>maximum+feather)return 0;float result=1;if(feather>0&&value<minimum)result=SmoothStep(minimum-feather,minimum,value);if(feather>0&&value>maximum)result=1-SmoothStep(maximum,maximum+feather,value);return result;}
        private static float SmoothStep(float edge0,float edge1,float value){float t=Math.Clamp((value-edge0)/MathF.Max(edge1-edge0,0.000001f),0,1);return t*t*(3-2*t);}
        private static float Lerp(float a,float b,float t)=>a+(b-a)*t;
    }
    private readonly record struct Rgb(float R,float G,float B)
    {
        public static Rgb Parse(string value){if(value.Length!=7||value[0]!='#')throw new FormatException($"Invalid color '{value}'."); return new(int.Parse(value.AsSpan(1,2),NumberStyles.HexNumber)/255f,int.Parse(value.AsSpan(3,2),NumberStyles.HexNumber)/255f,int.Parse(value.AsSpan(5,2),NumberStyles.HexNumber)/255f);}
        public static Rgb Lerp(Rgb a,Rgb b,float t)=>new(a.R+(b.R-a.R)*t,a.G+(b.G-a.G)*t,a.B+(b.B-a.B)*t);
    }
}
