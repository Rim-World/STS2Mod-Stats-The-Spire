using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using CommunityStats.Util;

namespace CommunityStats.Patches;

/// <summary>
/// Adds the power-source context prefix/postfix to third-party PowerModel hook
/// overrides. Third-party power types are discovered at combat setup, when
/// ModelDb is populated; official powers stay on the explicit registry in
/// PowerHookContextPatcher so their existing attribution rules do not change.
/// </summary>
public static class PowerHookAutoPatcher
{
    private static readonly HashSet<Type> ScannedTypes = new();
    private static Harmony? _harmony;
    private static HarmonyMethod? _prefix;
    private static HarmonyMethod? _postfix;

    public static void Attach(Harmony harmony, HarmonyMethod prefix, HarmonyMethod postfix)
    {
        _harmony = harmony;
        _prefix = prefix;
        _postfix = postfix;
    }

    /// <summary>
    /// Patch newly seen third-party power hook overrides. Idempotent; a failed
    /// type or method is logged and does not block combat setup.
    /// </summary>
    public static void EnsurePatched()
    {
        if (_harmony == null || _prefix == null || _postfix == null) return;

        try
        {
            var gameAssembly = typeof(PowerModel).Assembly;
            var types = new HashSet<Type>();
            foreach (var power in ModelDb.AllPowers)
            {
                for (var type = power.GetType(); type != null && type != typeof(PowerModel); type = type.BaseType)
                {
                    if (type.Assembly != gameAssembly)
                        types.Add(type);
                }
            }

            int patched = 0;
            int skipped = 0;
            int failed = 0;

            foreach (var type in types)
            {
                if (!ScannedTypes.Add(type)) continue;

                foreach (var method in type.GetMethods(
                             BindingFlags.Instance | BindingFlags.Public |
                             BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (!IsHookOverride(method))
                        continue;

                    var info = Harmony.GetPatchInfo(method);
                    if (info != null && (info.Prefixes.Count > 0 || info.Postfixes.Count > 0))
                    {
                        skipped++;
                        continue;
                    }

                    try
                    {
                        _harmony.Patch(method, _prefix, _postfix);
                        patched++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Safe.Warn($"[PowerAutoPatch] {type.FullName}.{method.Name}: {ex.Message}");
                    }
                }
            }

            if (patched > 0 || failed > 0)
            {
                Safe.Info($"[PowerAutoPatch] third-party hooks patched={patched} " +
                          $"skipped={skipped} failed={failed} types={types.Count}");
            }
        }
        catch (Exception ex)
        {
            Safe.Warn($"[PowerAutoPatch] deferred: {ex.Message}");
        }
    }

    private static bool IsHookOverride(MethodInfo method)
    {
        if (method.IsAbstract || method.IsStatic || method.ContainsGenericParameters)
            return false;
        if (method.ReturnType != typeof(Task))
            return false;

        var baseDefinition = method.GetBaseDefinition();
        if (baseDefinition == method || baseDefinition.DeclaringType == null)
            return false;

        return typeof(AbstractModel).IsAssignableFrom(baseDefinition.DeclaringType);
    }
}
