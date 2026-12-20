using BaseMod.Core;
using BaseMod.Core.Extensions;
using HarmonyLib;
using Il2Cpp;
using YC.GameplayMod.Components;
using YC.GameplayMod.Mods;

namespace YC.GameplayMod.Patches;

[HarmonyPatch(typeof(CharacterAttributes))]
internal class CharacterAttributesPatch
{
    internal static bool Prepare()
    {
        try
        {
            if (!SexChoiceRealismMod.IsModActive)
            {
                return false;
            }

            return true;
        }
        catch (Exception)
        {
            ModLogger.LogWarning($"{nameof(CharacterAttributesPatch)} not applied due exeption");
            return false;
        }
    }

    [HarmonyPostfix]
    [HarmonyWrapSafe]
    [HarmonyPatch(nameof(CharacterAttributes.Initialize))]
    [HarmonyPatch(nameof(CharacterAttributes.InitializeAlly))]
    static void CharacterAttributesInitializePostfix(CharacterAttributes __instance)
    {
        if (!string.IsNullOrWhiteSpace(__instance.characterSex.characterName))
        {
            __instance.AddModComponent<GameplayModComponent>();
        }
    }

    [HarmonyPostfix]
    [HarmonyWrapSafe]
    [HarmonyPatch(nameof(CharacterAttributes.Rest))]
    static void CharacterAttributesRestPostfix(CharacterAttributes __instance) => SexChoiceRealismMod.ResetSexCount(__instance);

    [HarmonyPrefix]
    [HarmonyWrapSafe]
    [HarmonyPatch(nameof(CharacterAttributes.IncreasePleasure))]
    static bool CharacterAttributesIncreasePleasurePrefix(CharacterAttributes __instance, bool __runOriginal, ref int ammount)
    {
        SexChoiceRealismMod.PleasureAmountUpdate(__instance, ref ammount);

        if (!__runOriginal)
        {
            return false;
        }

        return true;
    }
}
