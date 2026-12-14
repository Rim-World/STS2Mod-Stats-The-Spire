using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.Patches;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace StatsTheSpire.ResidualRiskProbe;

/// <summary>
/// Test-only characterization probe for three limits documented in 083-R:
/// 1. six inherited official power-hook gaps (two third-party types);
/// 2. per-model ceiling attribution for fractional hand-draw modifiers;
/// 3. abstract and generic hand-draw overrides outside the auto scan.
/// Synthetic AbstractModel shapes live in a companion assembly loaded only
/// after startup, so they do not disturb the game's model discovery.
/// </summary>
[ModInitializer("Initialize")]
public static class ResidualRiskProbe
{
    private const BindingFlags InstanceFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Type[] HandDrawArgs = { typeof(Player), typeof(decimal) };
    private static readonly MethodInfo? RecordDelta = typeof(HandDrawAutoPatcher).GetMethod(
        "RecordDelta", BindingFlags.Static | BindingFlags.NonPublic);

    private static Assembly? _syntheticAssembly;
    private static int _pass;
    private static int _fail;
    private static int _skip;
    private static bool _started;
    private static bool _blockAutoPlay;
    private static int _seed = 73001;

    private sealed class ScanSnapshot
    {
        public int RealNormal, RealLate, RealAbstract, RealGeneric;
        public int SynthNormal, SynthLate, SynthAbstract, SynthGeneric;
        public readonly List<string> RealAbstractNames = new();
        public readonly List<string> RealGenericNames = new();
        public readonly List<string> RealInheritedMisses = new();
        public readonly List<string> SynthInheritedMisses = new();
        public readonly List<string> SynthAbstractNames = new();
        public readonly List<string> SynthGenericNames = new();
    }

    public static void Initialize()
    {
        GD.Print("[ResidualRiskProbe] initialized");
        try
        {
            var harmony = new Harmony("test.residual_risk_probe_1200");
            var gateTarget = AccessTools.Method(typeof(NGame), "IsReleaseGame");
            if (gateTarget != null)
            {
                harmony.Patch(gateTarget,
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(ResidualRiskProbe), nameof(ForceReleaseFalse))));
            }
            harmony.PatchAll(typeof(ResidualRiskProbe).Assembly);
            GD.Print("[ResidualRiskProbe] Harmony patched");
        }
        catch (Exception ex)
        {
            GD.Print($"[ResidualRiskProbe] Harmony failed: {ex}");
        }

        try
        {
            var cm = CombatManager.Instance;
            if (cm != null)
            {
                cm.CombatBegan += OnCombatBegan;
                GD.Print("[ResidualRiskProbe] CombatBegan subscribed");
            }
        }
        catch (Exception ex)
        {
            GD.Print($"[ResidualRiskProbe] subscribe failed: {ex.Message}");
        }
    }

    public static bool ForceReleaseFalse(bool __result) => false;

    private static void Check(string name, bool ok, string detail)
    {
        GD.Print($"[ResidualRiskProbe] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
        if (ok) _pass++; else _fail++;
    }

    private static void Skip(string name, string detail)
    {
        GD.Print($"[ResidualRiskProbe] SKIP {name}: {detail}");
        _skip++;
    }

    private static void OnCombatBegan(CombatState state)
    {
        if (_started) return;
        _started = true;
        _blockAutoPlay = true;
        TaskHelper.RunSafely(Run(state));
    }

    private static async Task Run(CombatState state)
    {
        try
        {
            var tree = Engine.GetMainLoop() as SceneTree;
            var me = LocalContext.GetMe(state.Players);
            Check("local-player", me != null, me?.Character.Id.Entry ?? "null");
            if (me == null)
            {
                Finish(tree);
                return;
            }

            if (!await WaitUntil(() => me.PlayerCombatState?.Phase == PlayerTurnPhase.Play, 15000))
            {
                Check("play-phase", false, $"phase={me.PlayerCombatState?.Phase}");
                Finish(tree);
                return;
            }
            Check("play-phase", true, "play");

            CheckDiagnosticsBeforeSyntheticLoad();
            var realScan = CollectScan();
            ReportScan("real-before-synthetic", realScan);
            CheckRealScan(realScan);
            if (realScan.RealLate == 0)
                Skip("late-natural-runtime-sample", "no loaded real type declares ModifyHandDrawLate");

            Assembly? synthetic = LoadSyntheticAssembly();
            if (synthetic != null)
            {
                HandDrawAutoPatcher.EnsurePatched();
                CheckSyntheticPatchSurface(synthetic);
                var fullScan = CollectScan();
                ReportScan("after-synthetic-load", fullScan);
                CheckSyntheticScan(fullScan);
            }

            CheckInheritedOfficialGaps();
            CheckFractionalRounding(me);

            Finish(tree);
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[ResidualRiskProbe] fatal: {ex}");
            Finish(Engine.GetMainLoop() as SceneTree);
        }
    }

    // ── Installed patch surface ──────────────────────────────

    private static void CheckDiagnosticsBeforeSyntheticLoad()
    {
        try
        {
            var hd = HandDrawAutoPatcher.DescribeLastPass();
            var pw = PowerHookAutoPatcher.DescribeLastPass();
            GD.Print($"[ResidualRiskProbe] handdraw-diag-before: {hd}");
            GD.Print($"[ResidualRiskProbe] power-diag: {pw}");

            Check("handdraw-first-pass-no-failures", hd.Contains("failed=0"), hd);
            Check("handdraw-first-pass-real-only",
                hd.Contains("overrides=23") && hd.Contains("patched=23"), hd);
            Check("power-no-failures", PowerHookAutoPatcher.GetFailures().Count == 0,
                $"failures={PowerHookAutoPatcher.GetFailures().Count}");
        }
        catch (Exception ex)
        {
            Check("diagnostics-before-load", false, ex.ToString());
        }
    }

    private static Assembly? LoadSyntheticAssembly()
    {
        try
        {
            var dir = Path.GetDirectoryName(typeof(ResidualRiskProbe).Assembly.Location);
            if (string.IsNullOrEmpty(dir))
            {
                GD.Print("[ResidualRiskProbe] FAIL synthetic-assembly-location: probe assembly location is empty");
                _fail++;
                return null;
            }
            var path = Path.Combine(dir, "synthetic", "sts2_residual_risk_synthetic_1200.dll");
            bool exists = File.Exists(path);
            GD.Print($"[ResidualRiskProbe] synthetic-assembly-path: {path} exists={exists}");
            if (!exists)
            {
                Check("synthetic-assembly-loaded", false, "file missing");
                return null;
            }
            var probeAlc = AssemblyLoadContext.GetLoadContext(typeof(ResidualRiskProbe).Assembly);
            var gameAlc = AssemblyLoadContext.GetLoadContext(typeof(AbstractModel).Assembly);
            GD.Print($"[ResidualRiskProbe] load-contexts: probe='{probeAlc?.Name}' game='{gameAlc?.Name}' same={ReferenceEquals(probeAlc, gameAlc)}");
            var targetAlc = gameAlc ?? probeAlc ?? AssemblyLoadContext.Default;
            var assembly = targetAlc.LoadFromAssemblyPath(Path.GetFullPath(path));
            _syntheticAssembly = assembly;
            Check("synthetic-assembly-loaded", assembly != null, assembly?.FullName ?? "null");
            if (assembly != null)
            {
                var probeType = assembly.GetType("StatsTheSpire.ResidualRiskProbe.Synthetic.ProbeDirectDrawPower");
                bool sameBaseAssembly = probeType?.BaseType?.Assembly == typeof(AbstractModel).Assembly;
                bool samePlayer = probeType?.GetMethod("ModifyHandDraw")?.GetParameters().FirstOrDefault()?.ParameterType == typeof(Player);
                Check("synthetic-assembly-type-identity", sameBaseAssembly && samePlayer,
                    $"sameSts2={sameBaseAssembly} samePlayerType={samePlayer}");
            }
            return assembly;
        }
        catch (Exception ex)
        {
            Check("synthetic-assembly-loaded", false, ex.ToString());
            return null;
        }
    }

    private static void CheckSyntheticPatchSurface(Assembly synthetic)
    {
        try
        {
            var hd = HandDrawAutoPatcher.DescribeLastPass();
            GD.Print($"[ResidualRiskProbe] handdraw-diag-after: {hd}");
            Check("handdraw-second-pass-no-failures", hd.Contains("failed=0"), hd);
            Check("handdraw-second-pass-counts",
                hd.Contains("overrides=25") && hd.Contains("newCandidates=2"), hd);

            var direct = synthetic.GetType("StatsTheSpire.ResidualRiskProbe.Synthetic.ProbeDirectDrawPower");
            var directLate = synthetic.GetType("StatsTheSpire.ResidualRiskProbe.Synthetic.ProbeDirectLatePower");
            var abstractBase = synthetic.GetType("StatsTheSpire.ResidualRiskProbe.Synthetic.ProbeAbstractDrawBase");
            var inherited = synthetic.GetType("StatsTheSpire.ResidualRiskProbe.Synthetic.ProbeConcreteInheritedDraw");
            var genericDef = synthetic.GetType("StatsTheSpire.ResidualRiskProbe.Synthetic.ProbeGenericDrawPower`1");
            Check("synthetic-types-resolved",
                direct != null && directLate != null && abstractBase != null && inherited != null && genericDef != null,
                $"direct={direct != null} late={directLate != null} abstract={abstractBase != null} inherited={inherited != null} generic={genericDef != null}");
            if (direct == null || directLate == null || abstractBase == null || inherited == null || genericDef == null)
                return;

            var directMethod = direct.GetMethod("ModifyHandDraw", InstanceFlags | BindingFlags.DeclaredOnly, null, HandDrawArgs, null);
            var directLateMethod = directLate.GetMethod("ModifyHandDrawLate", InstanceFlags | BindingFlags.DeclaredOnly, null, HandDrawArgs, null);
            var abstractMethod = abstractBase.GetMethod("ModifyHandDraw", InstanceFlags | BindingFlags.DeclaredOnly, null, HandDrawArgs, null);
            var inheritedMethod = inherited.GetMethod("ModifyHandDraw", InstanceFlags, null, HandDrawArgs, null);
            var genericType = genericDef.MakeGenericType(typeof(int));
            var genericMethod = genericType.GetMethod("ModifyHandDraw", InstanceFlags, null, HandDrawArgs, null);

            Check("synthetic-direct-normal-patched", HasHandDrawPatch(directMethod),
                $"patched={HasHandDrawPatch(directMethod)}");
            Check("synthetic-direct-late-patched", HasHandDrawPatch(directLateMethod),
                $"patched={HasHandDrawPatch(directLateMethod)}");
            Check("synthetic-abstract-base-not-patched",
                abstractMethod != null && !HasHandDrawPatch(abstractMethod),
                $"declaredOn={abstractMethod?.DeclaringType?.Name ?? "null"} patched={HasHandDrawPatch(abstractMethod)}");
            Check("synthetic-concrete-inherited-not-patched",
                inheritedMethod != null && !HasHandDrawPatch(inheritedMethod),
                $"resolvedDeclaringType={inheritedMethod?.DeclaringType?.Name ?? "null"} patched={HasHandDrawPatch(inheritedMethod)}");
            Check("synthetic-generic-not-patched",
                genericMethod != null && !HasHandDrawPatch(genericMethod),
                $"declaringType={genericMethod?.DeclaringType?.Name ?? "null"} patched={HasHandDrawPatch(genericMethod)}");
        }
        catch (Exception ex)
        {
            Check("synthetic-patch-surface", false, ex.ToString());
        }
    }

    private static bool HasHandDrawPatch(MethodInfo? method)
    {
        if (method == null) return false;
        try
        {
            var info = Harmony.GetPatchInfo(method);
            return info != null && info.Prefixes.Any(p =>
                p.PatchMethod?.DeclaringType == typeof(HandDrawAutoPatcher));
        }
        catch
        {
            return false;
        }
    }

    // ── Declared overrides vs abstract/generic and inherited forms ──

    private static ScanSnapshot CollectScan()
    {
        var snapshot = new ScanSnapshot();
        var allTypes = new List<Type>();
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().ToArray())
        {
            if (assembly.IsDynamic) continue;
            Type[] types;
            try { types = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }
            catch { continue; }
            allTypes.AddRange(types.Where(t => t != null && typeof(AbstractModel).IsAssignableFrom(t)));
        }

        foreach (var type in allTypes)
        {
            bool isSynthetic = _syntheticAssembly != null && type.Assembly == _syntheticAssembly;
            foreach (var name in new[] { "ModifyHandDraw", "ModifyHandDrawLate" })
            {
                var method = type.GetMethod(name, InstanceFlags | BindingFlags.DeclaredOnly,
                    null, HandDrawArgs, null);
                if (!IsHandDrawOverrideRelaxed(method)) continue;
                if (isSynthetic)
                {
                    if (type.IsAbstract) { snapshot.SynthAbstract++; snapshot.SynthAbstractNames.Add($"{type.Name}.{name}"); }
                    else if (type.IsGenericTypeDefinition) { snapshot.SynthGeneric++; snapshot.SynthGenericNames.Add($"{type.Name}.{name}"); }
                    else if (name == "ModifyHandDrawLate") snapshot.SynthLate++;
                    else snapshot.SynthNormal++;
                }
                else
                {
                    if (type.IsAbstract) { snapshot.RealAbstract++; snapshot.RealAbstractNames.Add($"{type.Name}.{name}"); }
                    else if (type.IsGenericTypeDefinition) { snapshot.RealGeneric++; snapshot.RealGenericNames.Add($"{type.Name}.{name}"); }
                    else if (name == "ModifyHandDrawLate") snapshot.RealLate++;
                    else snapshot.RealNormal++;
                }
            }
        }

        foreach (var type in allTypes)
        {
            if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition) continue;
            bool isSynthetic = _syntheticAssembly != null && type.Assembly == _syntheticAssembly;
            foreach (var name in new[] { "ModifyHandDraw", "ModifyHandDrawLate" })
            {
                var declared = type.GetMethod(name, InstanceFlags | BindingFlags.DeclaredOnly,
                    null, HandDrawArgs, null);
                if (IsHandDrawOverrideRelaxed(declared)) continue;

                MethodInfo? inherited = null;
                try { inherited = type.GetMethod(name, InstanceFlags, null, HandDrawArgs, null); }
                catch { }
                if (inherited == null || !IsHandDrawOverrideRelaxed(inherited)) continue;
                var declaring = inherited.DeclaringType;
                if (declaring == null || (!declaring.IsAbstract && !declaring.IsGenericTypeDefinition)) continue;
                string label = $"{type.FullName}.{name} <- {declaring.Name}";
                if (isSynthetic) snapshot.SynthInheritedMisses.Add(label);
                else snapshot.RealInheritedMisses.Add(label);
            }
        }
        return snapshot;
    }

    private static void ReportScan(string stage, ScanSnapshot s)
    {
        GD.Print($"[ResidualRiskProbe] coverage-{stage}: real(normal={s.RealNormal} late={s.RealLate} " +
                 $"abstractDeclared={s.RealAbstract} genericDeclared={s.RealGeneric} inheritedMisses={s.RealInheritedMisses.Count}) " +
                 $"synthetic(direct={s.SynthNormal + s.SynthLate} normal={s.SynthNormal} late={s.SynthLate} " +
                 $"abstractDeclared={s.SynthAbstract} genericDeclared={s.SynthGeneric} inheritedMisses={s.SynthInheritedMisses.Count})");
        if (s.RealAbstractNames.Count > 0)
            GD.Print($"[ResidualRiskProbe] real-abstract-samples: {string.Join("; ", s.RealAbstractNames)}");
        if (s.RealGenericNames.Count > 0)
            GD.Print($"[ResidualRiskProbe] real-generic-samples: {string.Join("; ", s.RealGenericNames)}");
        if (s.RealInheritedMisses.Count > 0)
            GD.Print($"[ResidualRiskProbe] real-inherited-miss-samples: {string.Join("; ", s.RealInheritedMisses)}");
        if (s.SynthAbstractNames.Count > 0 || s.SynthGenericNames.Count > 0)
            GD.Print($"[ResidualRiskProbe] synthetic-skipped-declarations: abstract=[{string.Join("; ", s.SynthAbstractNames)}] generic=[{string.Join("; ", s.SynthGenericNames)}]");
        if (s.SynthInheritedMisses.Count > 0)
            GD.Print($"[ResidualRiskProbe] synthetic-inherited-misses: {string.Join("; ", s.SynthInheritedMisses)}");
    }

    private static void CheckRealScan(ScanSnapshot s)
    {
        Check("coverage-real-normal", s.RealNormal == 23, $"declared normal overrides={s.RealNormal}");
        Check("coverage-real-late", s.RealLate == 0, $"declared late overrides={s.RealLate}");
        Check("coverage-real-no-abstract-or-generic-declarations",
            s.RealAbstract == 0 && s.RealGeneric == 0,
            $"abstract={s.RealAbstract} generic={s.RealGeneric}");
        Check("coverage-real-no-inherited-misses", s.RealInheritedMisses.Count == 0,
            $"inheritedMisses={s.RealInheritedMisses.Count}");
        Check("coverage-no-synthetic-before-load",
            s.SynthNormal + s.SynthLate + s.SynthAbstract + s.SynthGeneric + s.SynthInheritedMisses.Count == 0,
            $"synthetic seen before load={s.SynthNormal + s.SynthLate + s.SynthAbstract + s.SynthGeneric + s.SynthInheritedMisses.Count}");
    }

    private static void CheckSyntheticScan(ScanSnapshot s)
    {
        Check("coverage-real-unchanged-after-synthetic",
            s.RealNormal == 23 && s.RealLate == 0 && s.RealAbstract == 0 && s.RealGeneric == 0 && s.RealInheritedMisses.Count == 0,
            $"normal={s.RealNormal} late={s.RealLate} abstract={s.RealAbstract} generic={s.RealGeneric} misses={s.RealInheritedMisses.Count}");
        Check("synthetic-direct-count", s.SynthNormal == 1 && s.SynthLate == 1,
            $"normal={s.SynthNormal} late={s.SynthLate}");
        Check("synthetic-skipped-declarations", s.SynthAbstract == 1 && s.SynthGeneric == 1,
            $"abstract={s.SynthAbstract} generic={s.SynthGeneric}");
        Check("synthetic-inherited-miss-detected", s.SynthInheritedMisses.Count == 1,
            $"inheritedMisses={s.SynthInheritedMisses.Count} [{string.Join("; ", s.SynthInheritedMisses)}]");
    }

    private static bool IsHandDrawOverrideRelaxed(MethodInfo? method)
    {
        if (method == null || method.IsStatic) return false;
        if (method.ReturnType != typeof(decimal)) return false;
        MethodInfo baseDefinition;
        try { baseDefinition = method.GetBaseDefinition(); }
        catch { return false; }
        if (baseDefinition.DeclaringType != typeof(AbstractModel)) return false;
        return baseDefinition.DeclaringType != method.DeclaringType;
    }

    // ── Six inherited official-hook gaps and their owners ───

    private static void CheckInheritedOfficialGaps()
    {
        try
        {
            var gameAssembly = typeof(PowerModel).Assembly;
            var pairs = new List<string>();
            var seenTypes = new HashSet<Type>();
            foreach (var power in ModelDb.AllPowers)
            {
                Type? powerType;
                try { powerType = power.GetType(); }
                catch { continue; }
                if (!seenTypes.Add(powerType)) continue;

                for (var type = powerType; type != null && type != typeof(PowerModel); type = type.BaseType)
                {
                    if (type.Assembly == gameAssembly) continue;
                    foreach (var method in type.GetMethods(InstanceFlags))
                    {
                        try
                        {
                            if (!IsTaskHookOverride(method)) continue;
                            if (method.DeclaringType?.Assembly != gameAssembly) continue;
                            if (HasContextPatch(method)) continue;
                            pairs.Add($"{type.FullName} -> {method.DeclaringType?.Name}.{method.Name}");
                        }
                        catch
                        {
                            // Ignore malformed third-party members.
                        }
                    }
                }
            }

            var distinct = pairs.Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList();
            var owners = distinct.Select(p => p.Split(new[] { " -> " }, StringSplitOptions.None)[0])
                .Distinct(StringComparer.Ordinal).ToList();
            GD.Print($"[ResidualRiskProbe] inherited-gap-pairs count={distinct.Count}: {string.Join(" | ", distinct)}");

            Check("inherited-gap-count", distinct.Count == 6, $"reflectedPairs={distinct.Count}");
            Check("inherited-gap-matches-diagnostic",
                PowerHookAutoPatcher.GetInheritedOfficialGaps().Count == 6
                && PowerHookAutoPatcher.DescribeLastPass().Contains("inheritedOfficialGaps=6"),
                PowerHookAutoPatcher.DescribeLastPass());
            Check("inherited-gap-two-thirdparty-owners",
                owners.Count == 2
                && owners.Any(o => o.Contains("LongDreamPower"))
                && owners.Any(o => o.Contains("YangDexterityPower")),
                $"owners=[{string.Join("; ", owners)}]");
            Check("inherited-gap-three-hooks-per-owner",
                owners.All(o => distinct.Count(p => p.StartsWith(o + " -> ", StringComparison.Ordinal)) == 3),
                string.Join(", ", owners.Select(o => $"{o}:{distinct.Count(p => p.StartsWith(o + " -> ", StringComparison.Ordinal))}")));
            Check("inherited-gap-hook-kinds",
                distinct.All(p => p.EndsWith(".BeforeApplied", StringComparison.Ordinal)
                                  || p.EndsWith(".AfterPowerAmountChanged", StringComparison.Ordinal)
                                  || p.EndsWith(".AfterSideTurnEnd", StringComparison.Ordinal)),
                "all six are BeforeApplied/AfterPowerAmountChanged/AfterSideTurnEnd");
        }
        catch (Exception ex)
        {
            Check("inherited-gap-analysis", false, ex.ToString());
        }
    }

    private static bool IsTaskHookOverride(MethodInfo method)
    {
        if (method.IsAbstract || method.IsStatic || method.ContainsGenericParameters) return false;
        if (method.ReturnType != typeof(Task)) return false;
        var baseDefinition = method.GetBaseDefinition();
        if (baseDefinition.MethodHandle == method.MethodHandle || baseDefinition.DeclaringType == null) return false;
        return typeof(AbstractModel).IsAssignableFrom(baseDefinition.DeclaringType);
    }

    private static bool HasContextPatch(MethodBase method)
    {
        var info = Harmony.GetPatchInfo(method);
        if (info == null) return false;
        return info.Prefixes.Any(p => p.PatchMethod?.DeclaringType == typeof(PowerHookContextPatcher))
               || info.Postfixes.Any(p => p.PatchMethod?.DeclaringType == typeof(PowerHookContextPatcher));
    }

    // ── Fractional ceiling attribution helper cases ─────────

    private readonly record struct Step(AbstractModel Model, decimal Input, decimal Result);

    private static void CheckFractionalRounding(Player me)
    {
        try
        {
            var fiddleCanon = ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == "Fiddle");
            var pendulumCanon = ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == "Pendulum");
            if (fiddleCanon == null || pendulumCanon == null)
            {
                Check("fraction-models-present", false,
                    $"fiddle={fiddleCanon != null} pendulum={pendulumCanon != null}");
                return;
            }
            AbstractModel a = fiddleCanon.ToMutable();
            AbstractModel b = pendulumCanon.ToMutable();
            string aId = a.Id.Entry;
            string bId = b.Id.Entry;
            GD.Print($"[ResidualRiskProbe] fraction-models: A={a.GetType().Name}/{aId} B={b.GetType().Name}/{bId}");
            if (RecordDelta == null)
            {
                Check("fraction-record-delta-reflected", false, "RecordDelta not found");
                return;
            }
            Check("fraction-record-delta-reflected", true, "private HandDrawAutoPatcher.RecordDelta");

            RunFraction("frac-A-then-B-0.3-plus-0.3", me, 5m,
                new[] { new Step(a, 5m, 5.3m), new Step(b, 5.3m, 5.6m) },
                expectedExtra: 1, new Dictionary<string, int> { [aId] = 1 });
            RunFraction("frac-B-then-A-0.3-plus-0.3", me, 5m,
                new[] { new Step(b, 5m, 5.3m), new Step(a, 5.3m, 5.6m) },
                expectedExtra: 1, new Dictionary<string, int> { [bId] = 1 });
            RunFraction("frac-0.6-plus-0.6-two-cards", me, 5m,
                new[] { new Step(a, 5m, 5.6m), new Step(b, 5.6m, 6.2m) },
                expectedExtra: 2, new Dictionary<string, int> { [aId] = 1, [bId] = 1 });
            RunFraction("frac-minus-0.4-no-loss", me, 5m,
                new[] { new Step(a, 5m, 6.0m), new Step(b, 6.0m, 5.6m) },
                expectedExtra: 1, new Dictionary<string, int> { [aId] = 1 });
            RunFraction("frac-plus-0.6-minus-0.6-cancel", me, 5m,
                new[] { new Step(a, 5m, 5.6m), new Step(b, 5.6m, 5.0m) },
                expectedExtra: 0, new Dictionary<string, int>());
        }
        catch (Exception ex)
        {
            Check("fractional-rounding", false, ex.ToString());
        }
        finally
        {
            ContributionMap.Instance.ClearPendingHandDrawBonus();
            ContributionMap.Instance.Clear();
        }
    }

    private static void RunFraction(string name, Player me, decimal start,
        Step[] steps, int expectedExtra, Dictionary<string, int> expected)
    {
        var map = ContributionMap.Instance;
        CombatTracker.Instance.OnCombatStart("residual_" + name, "probe", _seed++);
        map.Clear();
        HandDrawAutoPatcher.BeforeHookModifyHandDraw(me, start, out bool state);
        foreach (var step in steps)
            RecordDelta!.Invoke(null, new object?[] { step.Model, me, step.Input, step.Result });
        decimal final = steps[^1].Result;
        HandDrawAutoPatcher.AfterHookModifyHandDraw(final, start, state);

        int actualExtra = Math.Max(0, (int)Math.Ceiling(final) - (int)Math.Ceiling(start));
        int net = map.PendingHandDrawNet;
        var consumed = new Dictionary<string, int>();
        for (int i = 0; i < net; i++)
        {
            var c = map.ConsumeOneHandDrawBonus();
            if (c == null) break;
            consumed[c.Value.sourceId] = consumed.GetValueOrDefault(c.Value.sourceId) + 1;
        }
        map.ClearPendingHandDrawBonus();

        string Fmt(Dictionary<string, int> d) => d.Count == 0 ? "none" : string.Join(",", d.OrderBy(k => k.Key).Select(k => $"{k.Key}:{k.Value}"));
        bool same = actualExtra == expectedExtra && net == expectedExtra
                    && expected.Count == consumed.Count
                    && expected.All(kv => consumed.GetValueOrDefault(kv.Key) == kv.Value);
        Check(name, same, $"input={start}->{final} ceilExtra={actualExtra} planNet={net} consumed=[{Fmt(consumed)}] expected=[{Fmt(expected)}]");
    }

    private static void Finish(SceneTree? tree)
    {
        GD.Print($"[ResidualRiskProbe] RESULT {(_fail == 0 ? "PASS" : "FAIL")} pass={_pass} fail={_fail} skip={_skip}");
        tree?.Quit(_fail == 0 ? 0 : 1);
    }

    private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && sw.ElapsedMilliseconds < timeoutMs)
            await Task.Delay(50);
        return condition();
    }

    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.AutoPlay))]
    private static class AutoPlayGate
    {
        private static bool Prefix(ref Task __result)
        {
            if (_blockAutoPlay)
            {
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
    }
}
