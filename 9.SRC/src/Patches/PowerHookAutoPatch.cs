using System.Diagnostics;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using CommunityStats.Util;

namespace CommunityStats.Patches;

/// <summary>
/// Adds the power-source context prefix/postfix to third-party PowerModel hook
/// overrides. Third-party power types are discovered at combat setup, when
/// ModelDb is populated. Other mods' patches are never a reason to skip:
/// Harmony supports multiple prefixes/postfixes. Only our own context patch
/// makes a method count as already installed. Failed methods stay pending and
/// are retried at the next combat setup.
/// </summary>
public static class PowerHookAutoPatcher
{
    private const BindingFlags InstanceFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Harmony? _harmony;
    private static HarmonyMethod? _prefix;
    private static HarmonyMethod? _postfix;

    private static readonly HashSet<MethodBase> CompletedMethods = new();
    private static readonly Dictionary<MethodBase, string> Failures = new();
    private static readonly List<string> SharedMethods = new();
    private static readonly HashSet<RuntimeMethodHandle> InheritedOfficialGapMethods = new();
    private static readonly HashSet<RuntimeMethodHandle> InheritedOfficialEvaluated = new();
    private static readonly List<string> InheritedOfficialGapSamples = new();
    private static string _lastSummary = "not scanned";

    public static string DescribeLastPass()
    {
        var text = _lastSummary;
        if (Failures.Count > 0)
            text += " failed=[" + string.Join("; ", Failures.Select(f => $"{f.Key.DeclaringType?.Name}.{f.Key.Name}:{f.Value}")) + "]";
        if (SharedMethods.Count > 0)
            text += " shared=[" + string.Join("; ", SharedMethods) + "]";
        if (InheritedOfficialGapMethods.Count > 0)
            text += " inheritedOfficialGaps=" + InheritedOfficialGapMethods.Count
                    + " samples=[" + string.Join("; ", InheritedOfficialGapSamples) + "]";
        return text;
    }

    public static IReadOnlyList<string> GetSharedMethods() => SharedMethods;
    public static IReadOnlyList<string> GetInheritedOfficialGaps() => InheritedOfficialGapSamples;
    public static IReadOnlyDictionary<string, string> GetFailures()
        => Failures.ToDictionary(f => $"{f.Key.DeclaringType?.FullName}.{f.Key.Name}", f => f.Value);

    public static void Attach(Harmony harmony, HarmonyMethod prefix, HarmonyMethod postfix)
    {
        _harmony = harmony;
        _prefix = prefix;
        _postfix = postfix;
    }

    /// <summary>
    /// Patch newly seen third-party power hook overrides and retry methods
    /// whose previous install failed. Idempotent; one failure never blocks
    /// combat setup or the remaining methods.
    /// </summary>
    public static void EnsurePatched()
    {
        if (_harmony == null || _prefix == null || _postfix == null) return;
        var sw = Stopwatch.StartNew();

        try
        {
            var gameAssembly = typeof(PowerModel).Assembly;
            var types = new HashSet<Type>();
            var candidates = new HashSet<MethodBase>();
            int inheritedGapsNow = 0;

            foreach (var power in ModelDb.AllPowers)
            {
                Type? powerType;
                try { powerType = power.GetType(); }
                catch { continue; }

                for (var type = powerType; type != null && type != typeof(PowerModel); type = type.BaseType)
                {
                    if (type.Assembly == gameAssembly) continue;
                    types.Add(type);

                    // Overrides declared by this third-party type (and its
                    // third-party bases, visited by the loop above).
                    foreach (var method in type.GetMethods(InstanceFlags | BindingFlags.DeclaredOnly))
                    {
                        if (IsHookOverride(method))
                            candidates.Add(method);
                    }

                    // A third-party power can inherit an official hook without
                    // overriding it. We do not patch game methods automatically
                    // (original attribution stays on the explicit registry),
                    // but record gaps so they are visible instead of silent.
                    foreach (var inherited in type.GetMethods(InstanceFlags))
                    {
                        try
                        {
                            if (!IsHookOverride(inherited)) continue;
                            if (inherited.DeclaringType?.Assembly != gameAssembly) continue;
                            if (!InheritedOfficialEvaluated.Add(inherited.MethodHandle)) continue;
                            if (HasOurContextPatch(inherited)) continue;
                            if (!InheritedOfficialGapMethods.Add(inherited.MethodHandle)) continue;
                            inheritedGapsNow++;
                            if (InheritedOfficialGapSamples.Count < 12)
                                InheritedOfficialGapSamples.Add($"{inherited.DeclaringType?.Name}.{inherited.Name}");
                        }
                        catch
                        {
                            // Ignore malformed inherited members.
                        }
                    }
                }
            }

            int patched = 0, already = 0, failed = 0;
            bool hadWork = false;
            foreach (var method in candidates)
            {
                if (CompletedMethods.Contains(method)) continue;
                hadWork = true;

                if (HasOurContextPatch(method))
                {
                    CompletedMethods.Add(method);
                    Failures.Remove(method);
                    already++;
                    continue;
                }

                if (TryGetForeignOwners(method, out var sharedLabel))
                {
                    if (!SharedMethods.Contains(sharedLabel))
                    {
                        SharedMethods.Add(sharedLabel);
                        Safe.Info($"[PowerAutoPatch] shared method {sharedLabel} (installing context alongside other mods)");
                    }
                }

                try
                {
                    _harmony.Patch(method, _prefix, _postfix);
                    CompletedMethods.Add(method);
                    Failures.Remove(method);
                    patched++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Failures[method] = ex.Message;
                    Safe.Warn($"[PowerAutoPatch] {method.DeclaringType?.FullName}.{method.Name}: {ex.Message}");
                }
            }

            sw.Stop();
            if (hadWork || inheritedGapsNow > 0)
            {
                _lastSummary = $"thirdPartyTypes={types.Count} candidates={candidates.Count} " +
                               $"patched={patched} already={already} failed={failed} " +
                               $"shared={SharedMethods.Count} inheritedOfficialGaps={InheritedOfficialGapMethods.Count} " +
                               $"elapsedMs={sw.ElapsedMilliseconds}";
                Safe.Info($"[PowerAutoPatch] {_lastSummary}");
                if (inheritedGapsNow > 0)
                    Safe.Info($"[PowerAutoPatch] inherited official hooks without context: +{inheritedGapsNow}, " +
                              $"samples=[{string.Join("; ", InheritedOfficialGapSamples)}]");
            }
        }
        catch (Exception ex)
        {
            Safe.Warn($"[PowerAutoPatch] deferred: {ex.Message}");
        }
    }

    private static bool HasOurContextPatch(MethodBase method)
    {
        if (_harmony == null || _prefix == null || _postfix == null) return false;
        var info = Harmony.GetPatchInfo(method);
        if (info == null) return false;
        return info.Prefixes.Any(p => p.owner == _harmony.Id && p.PatchMethod == _prefix.method)
               || info.Postfixes.Any(p => p.owner == _harmony.Id && p.PatchMethod == _postfix.method);
    }

    private static bool TryGetForeignOwners(MethodBase method, out string label)
    {
        label = "";
        if (_harmony == null) return false;
        var info = Harmony.GetPatchInfo(method);
        if (info == null) return false;
        var owners = info.Prefixes.Select(p => p.owner)
            .Concat(info.Postfixes.Select(p => p.owner))
            .Where(o => o != _harmony.Id)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (owners.Count == 0) return false;
        label = $"{method.DeclaringType?.FullName}.{method.Name}<-{string.Join(",", owners)}";
        return true;
    }

    private static bool IsHookOverride(MethodInfo method)
    {
        if (method.IsAbstract || method.IsStatic || method.ContainsGenericParameters)
            return false;
        if (method.ReturnType != typeof(Task))
            return false;

        var baseDefinition = method.GetBaseDefinition();
        if (baseDefinition.MethodHandle == method.MethodHandle || baseDefinition.DeclaringType == null)
            return false;

        return typeof(AbstractModel).IsAssignableFrom(baseDefinition.DeclaringType);
    }
}
