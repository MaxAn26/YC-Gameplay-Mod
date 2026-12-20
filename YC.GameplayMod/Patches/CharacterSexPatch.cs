using BaseMod.Core;
using BaseMod.Core.Extensions;
using HarmonyLib;
using Il2Cpp;
using YC.GameplayMod.Components;
using YC.GameplayMod.Mods;

namespace YC.GameplayMod.Patches;

[HarmonyPatch(typeof(CharacterSex))]
internal class CharacterSexPatch
{
    internal static bool Prepare()
    {
        try
        {
            if (!DickStraponVisibilityMod.IsModActive)
            {
                return false;
            }

            return true;
        }
        catch (Exception)
        {
            ModLogger.LogWarning($"{nameof(CharacterSexPatch)} not applied due exeption");
            return false;
        }
    }

    [HarmonyPostfix]
    [HarmonyWrapSafe]
    [HarmonyPatch(nameof(CharacterSex.Start))]
    static void CharacterSexStartPostfix(CharacterSex __instance)
    {
        if (!string.IsNullOrWhiteSpace(__instance.characterName))
        {
            __instance.AddModComponent<GameplayModComponent>();
        }
    }

    [HarmonyPostfix]
    [HarmonyWrapSafe]
    [HarmonyPatch(nameof(CharacterSex.SetDick))]
    static void CharacterSexSetDickPostfix(CharacterSex __instance, bool dickVisibility) => DickStraponVisibilityMod.SetDick(__instance, dickVisibility);

    [HarmonyPrefix]
    [HarmonyWrapSafe]
    [HarmonyPatch(nameof(CharacterSex.NPCSetup))]
    static bool CharacterSexNPCSetupPrefix(CharacterSex __instance, bool __runOriginal)
    {
        if (__instance.characterAttributes is not null && !string.IsNullOrWhiteSpace(__instance.characterName))
        {
            ModLogger.LogDebug($"Customize character: {__instance.characterName}");
            CharacterBodyRandomizerMod.Randomize(__instance);
            CharacterBodyRandomizerMod.SetFutaState(__instance);
        }

        if (!__runOriginal)
        {
            return false;
        }

        return true;
    }
}
