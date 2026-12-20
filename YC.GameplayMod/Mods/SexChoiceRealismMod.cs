using System.Numerics;
using BaseMod.Core;
using BaseMod.Core.Extensions;
using BaseMod.Core.Utils;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;
using YC.GameplayMod.Components;
using YC.GameplayMod.Enums;
using YC.GameplayMod.Models;

namespace YC.GameplayMod.Mods;
internal class SexChoiceRealismMod
{
    #region Configuration
    internal static MelonPreferences_Entry<bool> Enabled;
    internal static MelonPreferences_Entry<bool> RandomPersonalityAlly;
    internal static MelonPreferences_Entry<bool> RandomPersonalityElite;
    internal static MelonPreferences_Entry<bool> RandomPersonalityEnemy;
    internal static MelonPreferences_Entry<bool> UpdateMoves;
    internal static MelonPreferences_Entry<bool> UsePlayerPreferredPositions;
    internal static MelonPreferences_Entry<bool> UseCumConditions;
    #endregion

    #region States
    internal static bool IsModActive => Enabled.Value;
    internal static List<SexMoveExtended> SexMoves { get; set; } = [];
    internal static List<PersonalitySexTags> PersonalitySexTypes { get; set; } = [];
    #endregion

    #region Storage
    internal static CharacterDataa Character => CharacterDataa.Instance;
    internal static SexSystem SexSystem;
    internal static SexMoveExtended LastMove;
    internal static IList<SexTag> AllSexTags;

    internal static PositionActionMode RequestedPositionMode = PositionActionMode.Any;
    internal static SexTag RequestedSexTag = SexTag.None;
    #endregion

    internal static void Load(PluginConfig config)
    {
        try
        {
            Enabled = config.Entry(nameof(SexChoiceRealismMod), nameof(Enabled), false,
                "Activates the modification", new PluginConfig.AcceptableValueList<bool>([true, false]));
            RandomPersonalityAlly = config.Entry(nameof(SexChoiceRealismMod), nameof(RandomPersonalityAlly), false,
                "Player companions will take random sex personality", new PluginConfig.AcceptableValueList<bool>([true, false]));
            RandomPersonalityElite = config.Entry(nameof(SexChoiceRealismMod), nameof(RandomPersonalityElite), false,
                "Elite enemies will take random sex personality", new PluginConfig.AcceptableValueList<bool>([true, false]));
            RandomPersonalityEnemy = config.Entry(nameof(SexChoiceRealismMod), nameof(RandomPersonalityEnemy), false,
                "Non-Elite enemies will take random sex personality", new PluginConfig.AcceptableValueList<bool>([true, false]));
            UpdateMoves = config.Entry(nameof(SexChoiceRealismMod), nameof(UpdateMoves), false,
                "Update SexMove.json", new PluginConfig.AcceptableValueList<bool>([true, false]));
            UsePlayerPreferredPositions = config.Entry(nameof(SexChoiceRealismMod), nameof(UsePlayerPreferredPositions), false,
                "Player will use ONLY preferred positions", new PluginConfig.AcceptableValueList<bool>([true, false]));
            UseCumConditions = config.Entry(nameof(SexChoiceRealismMod), nameof(UseCumConditions), true,
                "Extend sexmoves with predefined Cum conditions and character restriction. Alse enable", new PluginConfig.AcceptableValueList<bool>([true, false]));

            AllSexTags = Enum.GetValues<SexTag>();
        }
        catch (Exception ex)
        {
            ModLogger.LogError( ex );
        }
    }

    internal static void Prepare()
    {
        try
        {
            SexSystem = Zessentials.Instance.gameObject.GetComponentWithCast<SexSystem>();

            bool fromFile = false;
            if (JsonUtils.TryDeserialize(Core.PluginResources, "SexMoves.json", out List<SexMoveExtended> extendedSexMoves))
            {
                fromFile = true;
            }

            if (!fromFile)
            {
                List<SexMoveExtended> poses = GetSexMoves();
                poses.Sort();
                if (JsonUtils.TrySerialize(Core.PluginResources, "SexMoves.json", poses))
                {
                    extendedSexMoves = poses;
                    ModLogger.LogSuccess($"SexMoves.json was created in {Core.PluginResources}");
                    File.WriteAllText($"{Core.PluginResources}/KnownIds.txt", string.Join(", ", extendedSexMoves.Select(m => m.ID)));
                }
            }
            else if (UpdateMoves.Value)
            {
                List<SexMoveExtended> poses = GetSexMoves();
                List<int> newPoses = [];
                foreach (SexMoveExtended item in poses)
                {
                    SexMoveExtended move = extendedSexMoves.FirstOrDefault(p => p.ID == item.ID);
                    if (move is null)
                    {
                        if (!extendedSexMoves.Contains(item))
                        {
                            extendedSexMoves.Add(item);
                            newPoses.Add(item.ID);
                        }
                        else
                        {
                            move.Update(item);
                        }
                    }
                }

                extendedSexMoves.Sort();

                if (JsonUtils.TrySerialize(Core.PluginResources, "SexMoves.json", extendedSexMoves))
                {
                    ModLogger.LogSuccess($"SexMoves.json was updated in {Core.PluginResources}");
                    File.WriteAllText($"{Core.PluginResources}/KnownIds.txt", string.Join(", ", extendedSexMoves.Select(m => m.ID)));
                    File.WriteAllText($"{Core.PluginResources}/NewIds.txt", string.Join(", ", newPoses));
                }
                else
                {
                    ModLogger.LogInfo($"SexMoves.json was not updated");
                }
                UpdateMoves.Value = false;
            }

            if (extendedSexMoves.Count > 0)
            {
                SexMoves.Clear();
            }

            foreach (SexMoveExtended sexMove in extendedSexMoves)
            {
                if (!Character.statusDATA.DislikedSex.Contains(sexMove.ID) && !Character.statusDATA.DislikedThreesomeSex.Contains(sexMove.ID))
                {
                    SexMoves.Add(sexMove);
                }
            }

            if (!JsonUtils.TryDeserialize(Core.PluginResources, "PersonalitySexTags.json", out List<PersonalitySexTags> personalitySexTypes))
            {
                personalitySexTypes = GetPersonalitySexTypes();
                JsonUtils.TrySerialize(Core.PluginResources, "PersonalitySexTags.json", personalitySexTypes);
            }
            PersonalitySexTypes = personalitySexTypes;
        }
        catch (Exception ex)
        {
            ModLogger.LogError( ex );
        }
    }

    internal static int GetSexId(SexEncounter sexEncounter) => GetSexId(sexEncounter.CasterSex, sexEncounter.TargetSex, sexEncounter.IsThreesome ? sexEncounter.AssistSex : null);
    
    internal static int GetSexId(CharacterSex casterSex, CharacterSex targetSex, CharacterSex assistSex = null)
    {
        if (!Enabled.Value || SceneManager.GetActiveScene().buildIndex < 2)
        {
            ModLogger.LogInfo("Exit due execute condition");
            return -1;
        }

        if (casterSex is null || targetSex is null)
        {
            ModLogger.LogWarning("Exit due casterSex OR targetSex is NULL");
            return -1;
        }

        if (SexMoves.Count == 0)
        {
            ModLogger.LogWarning("Exit due EMPTY SexPositions");
            return -1;
        }

        if (!casterSex.gameObject.TryGetComponentWithCast(out GameplayModComponent casterComponent)
            || !targetSex.gameObject.TryGetComponentWithCast(out GameplayModComponent targetComponent))
        {
            return -1;
        }

        SexTag prefferSexTag = RequestedSexTag is not SexTag.None or SexTag.NoTag ? RequestedSexTag : SexTag.None;
        PositionActionMode prefferPositionAction = RequestedPositionMode is not PositionActionMode.None ? RequestedPositionMode : PositionActionMode.None;
        LastMove = null;

        // Reset Active state
        casterSex.IsActive = casterComponent.IsActiveRole;
        targetSex.IsActive = targetComponent.IsActiveRole;

        if (assistSex is not null && assistSex.gameObject.TryGetComponentWithCast(out GameplayModComponent _))
        {
            assistSex = casterSex.currentSexEncounter.AssistSex;
        }

        if (assistSex is not null)
        {
            assistSex.IsActive = casterSex.IsActive;
        }

        PositionGroup positionGroup = GetPositionGroup(casterSex, targetSex);
        casterSex.IsActive = GetSexActiveState(casterSex, positionGroup);
        targetSex.IsActive = GetSexActiveState(targetSex, positionGroup);

        if (assistSex is not null)
        {
            assistSex.IsActive = casterSex.IsActive;
        }
        
        List<(SexMoveExtended move, int score)> sexMoves = GetCharacterSexMoves(positionGroup, casterSex, targetSex, assistSex, prefferSexTag, prefferPositionAction);

        if (sexMoves.Count <= 0)
        {
            ModLogger.LogWarning("Exit due EMPTY character sexMoves");
            return -1;
        }

        SexMoveExtended move = ChooseWeightedRandom(sexMoves);
        LastMove = move;
        RequestedPositionMode = PositionActionMode.None;
        RequestedSexTag = SexTag.None;

        ModLogger.LogInfo($"SexID: {move?.ID ?? -1}; Caster role: {(casterSex.IsActive ? "Active" : "Passive")}; Target role: {(targetSex.IsActive ? "Active" : "Passive")}");
        return move is not null ? move.ID : -1;
    }

    internal static void ResetSexCount(CharacterAttributes characterAttributes)
    {
        if (characterAttributes.gameObject.TryGetComponentWithCast(out GameplayModComponent modComponent))
        {
            modComponent.CumsCount = 0;
            modComponent.SexCount = 0;
        }
    }

    internal static void PleasureAmountUpdate(CharacterAttributes characterAttributes, ref int amount)
    {
        if (!UseCumConditions.Value 
            || amount < 1
            || characterAttributes.characterSex.currentSexEncounter is null
            || LastMove is null)
        {
            return;
        }

        SexEncounter sexEncounter = characterAttributes.characterSex.currentSexEncounter;

        if (sexEncounter.IsCaster(characterAttributes))
        {
            UpdatePleasureAmount(LastMove.Caster.Cum, ref amount);
        }
        else if (sexEncounter.IsTarget(characterAttributes))
        {
            UpdatePleasureAmount(LastMove.Target.Cum, ref amount);
        }
        else if (sexEncounter.IsThreesome && sexEncounter.IsAssist(characterAttributes))
        {
            UpdatePleasureAmount(LastMove.Assist.Cum, ref amount);
        }

        void UpdatePleasureAmount(CharacterCumCondition cumCondition, ref int amount)
        {
            if (cumCondition is CharacterCumCondition.Always)
            {
                return;
            }

            switch (sexEncounter.Stage)
            {
                case 1:
                    if (!cumCondition.HasFlag(CharacterCumCondition.Dominated) && !cumCondition.HasFlag(CharacterCumCondition.FullDominated))
                    {
                        amount = RandomUtils.Chance(30, amount / 2, 0);
                    }
                    break;
                case 2:
                    if (!cumCondition.HasFlag(CharacterCumCondition.Dominated) && !cumCondition.HasFlag(CharacterCumCondition.PreDominated))
                    {
                        amount = RandomUtils.Chance(30, amount / 2, 0);
                    }
                    break;
                case 3:
                    if (!cumCondition.HasFlag(CharacterCumCondition.Idle))
                    {
                        amount = RandomUtils.Chance(30, amount / 2, 0);
                    }
                    break;
                case 4:
                    if (!cumCondition.HasFlag(CharacterCumCondition.Dominating) && !cumCondition.HasFlag(CharacterCumCondition.PreDominating))
                    {
                        amount = RandomUtils.Chance(30, amount / 2, 0);
                    }
                    break;
                case 5:
                    if (!cumCondition.HasFlag(CharacterCumCondition.Dominating) && !cumCondition.HasFlag(CharacterCumCondition.FullDominating))
                    {
                        amount = RandomUtils.Chance(30, amount / 2, 0);
                    }
                    break;
                default:
                    break;
            }
        }
    }

    internal static void RequirePosionMode(PositionActionMode actionMode)
    {
        RequestedPositionMode = actionMode;
        RequestedSexTag = SexTag.None;
    }

    internal static void RequireSexTag(SexTag sexTag)
    {
        RequestedPositionMode = PositionActionMode.None;
        RequestedSexTag = sexTag;
    }

    private static List<SexMoveExtended> GetSexMoves()
    {
        ModLogger.LogInfo("Creating SexMoves.json...");
        List<SexMoveExtended> poses = [];
        List<SexMoveExtended> preDefMoves = GetExtendedSexMoves();

        if (Zessentials.Instance.gameObject.TryGetComponentWithCast(out CombatHolder holder))
        {
            foreach (SexMove sexMove in holder.Sexmoves)
            {
                if (holder.AvailableSexMoves.Contains(sexMove.ID))
                {
                    poses.AddIfNotNull(CombineSexMove(sexMove));
                }
            }

            foreach (SexMove sexMove in holder.Threesomemoves)
            {
                poses.AddIfNotNull(CombineSexMove(sexMove));
            }
        }
        else
        {
            Il2CppReferenceArray<UnityEngine.Object> sexMoveObj = Resources.FindObjectsOfTypeAll(Il2CppType.From(typeof(SexMove)));
            foreach (UnityEngine.Object moveObj in sexMoveObj)
            {
                SexMove sexMove = moveObj.TryCast<SexMove>();
                if (sexMove is not null && sexMove.ID > 0 && sexMove.Type > 0)
                {
                    poses.AddIfNotNull(CombineSexMove(sexMove));
                }
            }
        }

        poses.Sort();

        return poses;

        SexMoveExtended CombineSexMove(SexMove sexMove)
        {
            var move = SexMoveExtended.CreateFromSexMove(sexMove);
            
            if (preDefMoves.TryGetItem(m => m.ID == sexMove.ID, out SexMoveExtended extended))
            {
                move = extended;
                move.UpdateFromSexMove(sexMove);
            }

            return move;
        }
    }

    private static List<PersonalitySexTags> GetPersonalitySexTypes()
    {
        List<PersonalitySexTags> personalitySexTypes = [];
        personalitySexTypes.Add(new PersonalitySexTags()
        {
            Id = 1,
            Name = "Balanced",
            Perform = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Universal | SexTag.Sensual,
                NeutralTags = SexTag.Service | SexTag.Wresting,
                AvoidTags = SexTag.Rough | SexTag.Smothering | SexTag.Spanking
            },
            Command = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Sensual | SexTag.Universal,
                NeutralTags = SexTag.Dominant | SexTag.Service,
                AvoidTags = SexTag.Rough | SexTag.Smothering | SexTag.Spanking
            }
        });
        personalitySexTypes.Add(new PersonalitySexTags()
        {
            Id = 2,
            Name = "Dominant",
            Perform = new PersonalitySexTags.SexTags
            {
                Modifier = 3,
                PreferredTags = SexTag.Dominant | SexTag.Rough | SexTag.Smothering | SexTag.Spanking,
                NeutralTags = SexTag.Universal | SexTag.Wresting,
                AvoidTags = SexTag.Service | SexTag.Sensual
            },
            Command = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Wresting,
                NeutralTags = SexTag.Rough | SexTag.Sensual | SexTag.Universal,
                AvoidTags = SexTag.Smothering | SexTag.Spanking | SexTag.Service
            }
        });
        personalitySexTypes.Add(new PersonalitySexTags()
        {
            Id = 3,
            Name = "Defensive",
            Perform = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Sensual | SexTag.Service,
                NeutralTags = SexTag.Universal,
                AvoidTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Smothering | SexTag.Wresting
            },
            Command = new PersonalitySexTags.SexTags
            {
                Modifier = 2,
                PreferredTags = SexTag.Sensual | SexTag.Service,
                NeutralTags = SexTag.Universal,
                AvoidTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Smothering
            }
        });
        personalitySexTypes.Add(new PersonalitySexTags()
        {
            Id = 4,
            Name = "Passionate",
            Perform = new PersonalitySexTags.SexTags
            {
                Modifier = 2,
                PreferredTags = SexTag.Rough | SexTag.Sensual | SexTag.Wresting,
                NeutralTags = SexTag.Dominant | SexTag.Universal,
                AvoidTags = SexTag.Service
            },
            Command = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Dominant | SexTag.Rough | SexTag.Smothering,
                NeutralTags = SexTag.Wresting | SexTag.Sensual,
                AvoidTags = SexTag.Service
            }
        });
        personalitySexTypes.Add(new PersonalitySexTags()
        {
            Id = 5,
            Name = "Submissive",
            Perform = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Service,
                NeutralTags = SexTag.Universal | SexTag.Sensual,
                AvoidTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Smothering | SexTag.Wresting
            },
            Command = new PersonalitySexTags.SexTags
            {
                Modifier = 3,
                PreferredTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Smothering,
                NeutralTags = SexTag.Sensual,
                AvoidTags = SexTag.Wresting
            }
        });
        personalitySexTypes.Add(new PersonalitySexTags()
        {
            Id = 6,
            Name = "Trickster",
            Perform = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Rough | SexTag.Smothering | SexTag.Wresting,
                NeutralTags = SexTag.Universal | SexTag.Dominant | SexTag.Sensual,
                AvoidTags = SexTag.Service
            },
            Command = new PersonalitySexTags.SexTags
            {
                Modifier = 1,
                PreferredTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking,
                NeutralTags = SexTag.Wresting | SexTag.Sensual,
                AvoidTags = SexTag.Service
            }
        });

        return personalitySexTypes;
    }

    private static CharacterStatus GetCharacterStatus(CharacterAttributes characterAttributes)
    {
        CharacterStatus status = CharacterStatus.None;

        if (characterAttributes.activeBuffs.Count > 0)
        {
            foreach (CombatBuffUI buffUI in characterAttributes.activeBuffs)
            {
                if (buffUI.buff.buffName.Contains("Aroused"))
                {
                    status |= CharacterStatus.Aroused;
                }

                if (buffUI.buff.buffName.Contains("Collar"))
                {
                    status |= CharacterStatus.Collared;
                }

                if (buffUI.buff.buffName.Contains("Charmed"))
                {
                    status |= CharacterStatus.Charmed;
                }

                if (buffUI.buff.buffName.Contains("Slut collar"))
                {
                    status |= CharacterStatus.SlutCollar;
                }

                if (buffUI.buff.buffName.Contains("Submission collar"))
                {
                    status |= CharacterStatus.SubmissiveCollar;
                }
            }
        }

        return status;
    }

    private static PositionGroup GetPositionGroup(CharacterSex casterSex, CharacterSex targetSex)
    {
        try
        {
            int sexChance = 40;
            if (casterSex.gameObject.TryGetComponentWithCast(out GameplayModComponent casterComponent)
                && targetSex.gameObject.TryGetComponentWithCast(out GameplayModComponent targetComponent))
            {
                int casterBonus = GetBonus(casterComponent);
                int targetBonus = GetBonus(targetComponent);

                sexChance = Math.Clamp(targetBonus + casterBonus, 5, 95);
            }

            PositionGroup group = RandomUtils.Chance(sexChance) ? PositionGroup.Sex : PositionGroup.Foreplay;

            ModLogger.LogInfo($"Select Sex moves: Chance: {sexChance} => Type: {group}");
            return group;

            static int GetBonus(GameplayModComponent component)
            {
                CharacterStatus status = GetCharacterStatus(component.Attributes);

                int bonus = 0;

                bonus -= component.CumsCount * 5;
                bonus += (component.SexCount - component.CumsCount) * 10;
                bonus += (component.Attributes.currentPleasure <= 0 ? 0 : Math.Min(component.Attributes.currentPleasure / 2500, 1)) * 5;
                bonus += status.HasFlag(CharacterStatus.Aroused) ? 5 : 0;
                bonus += status.HasFlag(CharacterStatus.Charmed) ? 5 : 0;
                bonus += status.HasFlag(CharacterStatus.SlutCollar) ? 5 : 0;
                bonus += status.HasFlag(CharacterStatus.SubmissiveCollar) ? 5 : 0;

                return Math.Max(bonus, 0);
            }
        }
        catch (Exception ex)
        {
            ModLogger.LogError(ex);
            return PositionGroup.Any;
        }
    }

    private static bool GetSexActiveState(CharacterSex characterSex, PositionGroup positionGroup)
    {
        bool newState = characterSex.IsActive;

        if (characterSex.IsMale)
        {
            newState = !characterSex.IsFemboy;
        }
        else if (positionGroup is PositionGroup.Foreplay)
        {
            newState = characterSex.IsFuta;
        }

        if (newState != characterSex.IsActive)
        {
            ModLogger.LogInfo($"{characterSex.characterName}: Update character IsActive state");
        }

        return newState;
    }

    private static List<(SexMoveExtended move, int score)> GetCharacterSexMoves(PositionGroup positionGroup, CharacterSex casterSex, CharacterSex targetSex, CharacterSex assistSex, SexTag prefferSexTag = SexTag.None, PositionActionMode prefferPositionAction = PositionActionMode.None)
    {
        List<(SexMoveExtended move, int score)> sexMoves = [];
        CharacterGender casterGender = GetCharacterGender(casterSex);
        CharacterRole casterRole = casterSex.IsActive ? CharacterRole.Active : CharacterRole.Passive;

        CharacterGender targetGender = GetCharacterGender(targetSex);
        CharacterRole targetRole = targetSex.IsActive ? CharacterRole.Active : CharacterRole.Passive;

        bool isThreesome = assistSex is not null && casterSex.currentSexEncounter?.IsThreesome == true;
        CharacterGender assistGender = isThreesome ? GetCharacterGender(assistSex) : CharacterGender.Any;
        CharacterRole assistRole = isThreesome
            ? assistSex.IsActive ? CharacterRole.Active : CharacterRole.Passive
            : CharacterRole.Any;

        int personalityId = casterSex.gameObject.TryGetComponentWithCast(out GameplayModComponent casterComponent)
            ? casterComponent.PersonalityId
            : 0;
        PersonalitySexTags personality = PersonalitySexTypes.FirstOrDefault(t => t.Id == personalityId)?.UpdateByStatus(GetCharacterStatus(casterSex.characterAttributes));

        CharacterStatus targetStatus = GetCharacterStatus(targetSex.characterAttributes);
        if (targetStatus is CharacterStatus.Charmed)
        {
            prefferSexTag = SexTag.None;
            prefferPositionAction = PositionActionMode.Command;
        }

        foreach (SexMoveExtended sexMove in SexMoves)
        {
            if (sexMove.IsDisabled)
            {
                continue;
            }

            if (!positionGroup.HasFlag(sexMove.PositionGroup))
            {
                continue;
            }

            if (sexMove.ID == casterSex.currentSexEncounter?.SexID)
            {
                continue;
            }

            if (sexMove.IsThreesome != isThreesome)
            {
                continue;
            }

            if (!CheckMainRolesAndGenders(sexMove, casterGender, casterRole, targetGender, targetRole))
            {
                continue;
            }

            if (sexMove.IsThreesome && ((sexMove.Assist.Gender & assistGender) == 0 || (sexMove.Assist.Role & assistRole) == 0))
            {
                continue;
            }

            int score = 0;
            if (casterSex.IsPlayer && UsePlayerPreferredPositions.Value)
            {
                if (!Character.statusDATA.PreferredSex.Contains(sexMove.ID))
                {
                    continue;
                }

                score = 1;
            }
            else
            {
                score = GetPositionScore(sexMove, personality, prefferSexTag, prefferPositionAction);
            }

            sexMoves.Add((sexMove, score));
        }
        ModLogger.LogDebug($"Selected Sex moves: {sexMoves.Count} / {SexMoves.Count}");

        return sexMoves;
    }

    private static CharacterGender GetCharacterGender(CharacterSex characterSex)
    {
        CharacterGender gender = characterSex.IsMale 
            ? CharacterGender.Male 
            : characterSex.IsFuta ? CharacterGender.Futa : CharacterGender.Female;

        return gender;
    }

    private static bool CheckMainRolesAndGenders(SexMoveExtended sexMove, CharacterGender casterGender, CharacterRole casterRole, CharacterGender targetGender, CharacterRole targetRole)
    {
        // Обычная проверка
        if ((sexMove.Caster.Gender & casterGender) != 0 && (sexMove.Caster.Role & casterRole) != 0
            && (sexMove.Target.Gender & targetGender) != 0 && (sexMove.Target.Role & targetRole) != 0)
        {
            return true;
        }

        // Реверс только если поза универсальная
        if (sexMove.IsCommand && sexMove.IsPerform)
        {
            if ((sexMove.Caster.Gender & targetGender) != 0 && (sexMove.Caster.Role & targetRole) != 0
                && (sexMove.Target.Gender & casterGender) != 0 && (sexMove.Target.Role & casterRole) != 0)
            {
                return true;
            }
        }

        return false;
    }

    private static int GetPositionScore(SexMoveExtended sexMove, PersonalitySexTags personality, SexTag prefferSexTag = SexTag.None, PositionActionMode prefferPositionAction = PositionActionMode.None)
    {
        if (personality == null)
        {
            return 1;
        }

        int score = 0;
        if (sexMove.IsPerform || !sexMove.IsCommand)
        {
            score += GetWeight(sexMove.SexTags, personality.Perform);
        }

        if (sexMove.IsCommand)
        {
            score += GetWeight(sexMove.SexTags, personality.Command);
        }

        if (prefferSexTag is not SexTag.None)
        {
            if ((sexMove.SexTags & prefferSexTag) == prefferSexTag)
            {
                score *= 4;
            }
            else if ((sexMove.SexTags & prefferSexTag) != 0)
            {
                score *= 2;
            }
        }

        if (prefferPositionAction is not PositionActionMode.None)
        {
            if ((sexMove.PositionAction & prefferPositionAction) == prefferPositionAction)
            {
                score *= 4;
            }
            else if ((sexMove.PositionAction & prefferPositionAction) != 0)
            {
                score *= 2;
            }
        }

        int modifier = sexMove.IsCommand && sexMove.IsPerform
            ? Math.Max(personality.Perform.Modifier, personality.Command.Modifier)
            : sexMove.IsCommand ? personality.Command.Modifier : personality.Perform.Modifier;

        score *= Math.Max(modifier, 1);

        return score == 0 ? 1 : Math.Max(score, 0);

        static int GetWeight(SexTag tags, PersonalitySexTags.SexTags personalityTags)
        {
            int preferredScore = 5;
            int neutralScore = 2;
            int avoidScore = 3;

            int prefferedCount = BitOperations.PopCount((uint)(tags & personalityTags.PreferredTags));
            int neutralCount = BitOperations.PopCount((uint)(tags & personalityTags.NeutralTags));
            int avoidCount = BitOperations.PopCount((uint)(tags & personalityTags.AvoidTags));
            int totalCount = prefferedCount + neutralCount + avoidCount;

            int weight = 0;
            weight += prefferedCount * RandomUtils.Int32(preferredScore - 1, preferredScore + 1);
            weight += neutralCount * RandomUtils.Int32(neutralScore - 1, neutralScore + 1);
            weight -= avoidCount * RandomUtils.Int32(avoidScore - 1, avoidScore + 1);

            if (totalCount > 0)
            {
                weight /= totalCount;
            }

            return weight;
        }
    }

    private static SexMoveExtended ChooseWeightedRandom(List<(SexMoveExtended move, int score)> moves)
    {
        int totalWeight = moves.Sum(m => m.score);
        if (totalWeight == 0)
        {
            return null;
        }

        int roll = UnityEngine.Random.Range(0, totalWeight);
        int current = 0;

        foreach ((SexMoveExtended move, int score) in moves)
        {
            if (score <= 0)
            {
                continue;
            }

            current += score;
            if (roll < current)
            {
                return move;
            }
        }

        return null;
    }

    private static List<SexMoveExtended> GetExtendedSexMoves()
    {
        List<SexMoveExtended> sexMoves = [
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 1,
                Name = "Ground oral",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 2,
                Name = "Kneeling oral (Perform)",
                Description = "Get on your knees and perform and give an oral to your partner.",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 3,
                Name = "Kneeling oral (Command)",
                Description = "Command your partner to get on their knees and give you an oral.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 4,
                Name = "Kneeling oral II (Perform)",
                Description = "Get on your knees and perform and give an oral to your ",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 5,
                Name = "Kneeling oral II (Command)",
                Description = "Command your partner to get on their knees and give you an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 6,
                Name = "Ground oral II (Perform)",
                Description = "Get on top of your partner and fuck their mouth",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 7,
                Name = "Wrestler's oral",
                Description = "Get on top of your partner, and make them give you an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 8,
                Name = "Trap N suck",
                Description = "Trap your opponent, and sit on top of their face",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 9,
                Name = "Ground sixty nine",
                Description = "Get to ground with your partner in a sixty nine position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 10,
                Name = "Standing sixty nine",
                Description = "Grab your partner and give and oral to them, while they give you an oral as well",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 11,
                Name = "Folded pin oral",
                Description = "Sit on your partners face, trying to pin them down.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Smothering | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 12,
                Name = "Ground oral III (Perform)",
                Description = "Get on to the ground and give an oral to your partner.",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 13,
                Name = "Ground oral III (Command)",
                Description = "Command your partner to get on their knees and give you an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 14,
                Name = "Kneeling oral III (Perform)",
                Description = "Get on your knees and perform  an oral to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 15,
                Name = "Kneeling oral III (Command)",
                Description = "Command your partner to get on their knees and give you an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 16,
                Name = "Kneeling oral IV (Perform)",
                Description = "Get on your knees and perform  an oral to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 17,
                Name = "Kneeling oral IV (Command)",
                Description = "Command your partner to get on their knees and give you an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 18,
                Name = "Ground oral II (Command)",
                Description = "Get to the ground and command your partner to fuck your mouth",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 19,
                Name = "Hips up oral (Perform)",
                Description = "Grab your partners hips up and give them an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 20,
                Name = "Hips up oral (Command)",
                Description = "Lay on the ground and command your partner to pick up your hips and give you oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 21,
                Name = "Kneeling oral V (Perform)",
                Description = "Get on your knees and perform  an oral to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 22,
                Name = "Kneeling oral V (Command)",
                Description = "Command your partner to get on their knees and give you an oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 23,
                Name = "Laying oral (perform)",
                Description = "-",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 24,
                Name = "Laying oral (Command)",
                Description = "",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = true,
                Type = 1,
                ID = 25,
                Name = "Random Oral (Perform)",
                Description = "Perform a random oral on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = true,
                Type = 1,
                ID = 26,
                Name = "Random Oral (Command)",
                Description = "Command your partner to perform an oral on you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 29,
                Name = "Wrestler oral II (Perform)",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Service | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 30,
                Name = "Wrestler oral II (Command)",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 33,
                Name = "Sensual oral (Perform)",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 34,
                Name = "Sensual oral (Command)",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 35,
                Name = "Atlantean Oral (Perform)",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 1,
                ID = 36,
                Name = "Atlantean Oral (Command)",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 51,
                Name = "Standing handjob",
                Description = "While standing perform a handjob on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.FullDominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 52,
                Name = "Table handjob",
                Description = "While having your knees on the ground, perform a handjob to your partner (who is also on this position)",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 53,
                Name = "Piledriver handjob",
                Description = "Perform a piledriver movement, and then a handjob on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 54,
                Name = "Ground handjob",
                Description = "While laying on the ground, perform a handjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 55,
                Name = "Trap handjob",
                Description = "Sit behind your partner, trap their body and then perform a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 56,
                Name = "Trap handjob II",
                Description = "Stand behind your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 57,
                Name = "Legscissor handjob",
                Description = "Trap your partners head with your legs and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 58,
                Name = "Bodyscissors handjob",
                Description = "Trap your partners torso with your legs and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 59,
                Name = "Mounting handjob",
                Description = "Mount on your partners chest and perform a handjob.",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 60,
                Name = "Legscissor handjob II",
                Description = "Trap your partners head with your legs and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 61,
                Name = "Kneeling trap handjob",
                Description = "knee behind your partner, trap their body and then perform a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 62,
                Name = "Backbreaker handjob",
                Description = "Perform a wrestling movement on your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 63,
                Name = "Wrestler handjob I",
                Description = "Perform a wrestling movement on your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 64,
                Name = "Wrestler handjob II",
                Description = "Perform a wrestling movement on your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 65,
                Name = "Wrestler handjob III",
                Description = "Perform a wrestling movement on your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 66,
                Name = "Wrestler handjob IV",
                Description = "Perform a wrestling movement on your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 67,
                Name = "Kneeling handjob I (Perform)",
                Description = "Get on your knees and perform a handjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = true,
                Type = 2,
                ID = 70,
                Name = "Random handjob",
                Description = "Perform a random handjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 71,
                Name = "Kneeling handjob I (Command)",
                Description = "Command your partner to get on their knees and perform a handjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 72,
                Name = "Kissing handjob",
                Description = "Kiss your partner and give them a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 74,
                Name = "Spoiling handjob (Perform)",
                Description = "Grab your partner and perform a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 2,
                ID = 75,
                Name = "Spoiling handjob (Command)",
                Description = "Command your partner to spoil you and give you a handjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 101,
                Name = "Boob lick",
                Description = "Grab your partners boobs and lick them",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 102,
                Name = "Boob grab",
                Description = "Grab your partners boobs, or make your partner grab yours",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 103,
                Name = "Breast smother",
                Description = "Use your boobs to smother your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Smothering
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 104,
                Name = "Bearhug titsuck",
                Description = "Perform a bearhug on your partner and then suck her boobs",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 105,
                Name = "Kneeling titjob I (Perform)",
                Description = "Get on your knees and perform a titjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 106,
                Name = "Laying titjob (Perform)",
                Description = "Get to the ground and perform a titjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 107,
                Name = "Laying titjob II (Perform)",
                Description = "Get on your knees, pick your partners hips up and perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 108,
                Name = "Headscissor titjob",
                Description = "Trap your partner with your legs and perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 109,
                Name = "Trap breast fondle",
                Description = "Sit behind your partner and grab her boobs",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 110,
                Name = "Breastsmother II",
                Description = "Attempt to erotically smother your partner with your boobs",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Smothering | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 111,
                Name = "Laying titjob III (Perform)",
                Description = "Get on your knees, pick your partners hips up and perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Service | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 112,
                Name = "Kneeling titjob II (Perform)",
                Description = "Get on your knees, pick your partners hips up and perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 113,
                Name = "Backbreaker tit suck",
                Description = "Perform a wrestling move on your partner and suck their breasts",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 114,
                Name = "Ground titfuck II (Perform)",
                Description = "Lay on your partner and fuck their tits",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 115,
                Name = "Ground titfuck I (Perform)",
                Description = "Get on top of your partner and fuck her tits",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 116,
                Name = "Kneeling titjob III (Perform)",
                Description = "Get on your knees and grab your breasts to perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 117,
                Name = "Kneeling breastsmother",
                Description = "Attempt to erotically smother your partner with your boobs",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Smothering | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 118,
                Name = "Wrestlers breastsmother",
                Description = "Attempt to erotically smother your partner with your boobs",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Smothering | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 119,
                Name = "Kneeling titjob IV (Perform)",
                Description = "Get on your knees, pick your breasts and perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Service
            },
            new() {
                IsDisabled = true,
                Type = 3,
                ID = 120,
                Name = "Random breastplay",
                Description = "Perform a random breastplay type movement",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 121,
                Name = "Piledriver titjob",
                Description = "Get on your knees, pick your breasts and perform a titjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 122,
                Name = "Kneeling titjob I (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 123,
                Name = "Kneeling titjob II (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 124,
                Name = "Kneeling titjob III (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 125,
                Name = "Kneeling titjob IV (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 126,
                Name = "Laying titjob I (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 127,
                Name = "Laying titjob II (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 128,
                Name = "Laying titjob III (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 129,
                Name = "Ground titfuck 1 (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 130,
                Name = "Ground titfuck II (Command)",
                Description = "Command your partner to get on their knees and performa titjob to you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 131,
                Name = "Sensual laying titjob (Perform)",
                Description = "Seductively perform a titjob on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 132,
                Name = "Sensual laying titjob (Command)",
                Description = "Tell your partner to perform a titjob on you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 133,
                Name = "Wrestlers titjob (Perform)",
                Description = "Seductively perform a titjob on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Service | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 3,
                ID = 134,
                Name = "Wrestlers titjob (Command)",
                Description = "Tell your partner to perform a titjob on you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 151,
                Name = "Standing footjob I",
                Description = "Grab your partners legs and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 152,
                Name = "Laying footjob",
                Description = "Get to the ground and perform a footjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 153,
                Name = "Laying footjob II",
                Description = "Get to the ground and perform a footjob to your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 154,
                Name = "Trap footjob",
                Description = "Sit behind your partner, trap their body and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 155,
                Name = "Wrestlers footjob",
                Description = "Trap your partners head with your legs and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 156,
                Name = "Asssmother footjob",
                Description = "Drag your partners face to your ass and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Smothering
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 157,
                Name = "Facesit footjob (Perform)",
                Description = "Sit on top of your partners face and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 158,
                Name = "Laying footjob III",
                Description = "Command your partner to lay down and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 159,
                Name = "Standing footjob II",
                Description = "Grab your partners legs and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle | CharacterCumCondition.PreDominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.PreDominated | CharacterCumCondition.Idle | CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 160,
                Name = "Stepping footjob (Perform)",
                Description = "Make your partner lay on the ground and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.FullDominated,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 161,
                Name = "Facesit footjob (Command)",
                Description = "Lay on your back and command your partner to sit on top of your face and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 162,
                Name = "Seductive footjob (Perform)",
                Description = "",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 163,
                Name = "Seductive footjob (Command)",
                Description = "",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 166,
                Name = "Trap footjob II",
                Description = "Trap your partner and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = true,
                Type = 4,
                ID = 167,
                Name = "Random footjob",
                Description = "Perform a random footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 168,
                Name = "Stepping footjob (Command)",
                Description = "Make your partner lay on the ground and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.FullDominating,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 169,
                Name = "Villain footjob (Perform)",
                Description = "Get behind your partner and perform a kinky footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 170,
                Name = "Villain footjob (Command)",
                Description = "Command your partner to perform a kinky footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 171,
                Name = "Spoiling footjob (Perform)",
                Description = "Grab your partner and perform a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 4,
                ID = 172,
                Name = "Spoiling footjob (Command)",
                Description = "Command your partner to spoil you and give you a footjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 201,
                Name = "Standing kiss",
                Description = "While standing grab and kiss your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 202,
                Name = "Ground kiss",
                Description = "Get to the ground with your partner and kiss them",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 203,
                Name = "Ass tease",
                Description = "Stand in front of your partner and teasse them with your ass",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 204,
                Name = "Bearhug",
                Description = "Grab and lift your partner in a bearhug",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 205,
                Name = "Ass smother",
                Description = "Grab your partner and put their face in your ass",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 206,
                Name = "Facesit (Perform)",
                Description = "Sit on top of your partners face",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Smothering
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 207,
                Name = "Assjob",
                Description = "Sit on top of your partner and arouse them with your ass",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 208,
                Name = "Laying thighjob (Perform)",
                Description = "While laying on top of your partner perform a thighjob",
                Caster = new() {
                    Cum = CharacterCumCondition.FullDominated,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Service | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 209,
                Name = "Standing thighjob (Perform)",
                Description = "While standing perform a thighjob on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 210,
                Name = "Standing spanking",
                Description = "While standing spank your partners ass",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 211,
                Name = "Ground spanking",
                Description = "Bring your partner to the ground and spank their ass",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated | CharacterCumCondition.Idle,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 212,
                Name = "Wrestlers spanking",
                Description = "Grapple with your partner and attempt to spank them",
                Caster = new() {
                    Cum = CharacterCumCondition.Dominated,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Spanking | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 213,
                Name = "Facesit II",
                Description = "Sit on top of your partners face",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Smothering | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 214,
                Name = "Ground assjob",
                Description = "Lay down and let your partner get on top of you and perform an assjob to them",
                Caster = new() {
                    Cum = CharacterCumCondition.SexToy,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 215,
                Name = "Facesit (Command)",
                Description = "Command your partner to sit on your face",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 216,
                Name = "Facesit II (Command)",
                Description = "Command your partner to sit on your face",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 217,
                Name = "Laying thighjob (Command)",
                Description = "Lay on the ground and command your partner to perform a thighjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Dominating,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 218,
                Name = "Standing thighjob (Command)",
                Description = "Command your partner to perform a thighjob on you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 219,
                Name = "Standing thighjob II (Perform)",
                Description = "While standing perform a thighjob on your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 220,
                Name = "Standing thighjob II (Command)",
                Description = "Command your partner to perform a thighjob on you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 221,
                Name = "Submission spanking (Perform)",
                Description = "Grab your partner, pin them to the ground and spank their butt",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Spanking | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 222,
                Name = "Laying thighjob II (Perform)",
                Description = "While laying on top of your partner perform a thighjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 223,
                Name = "Laying thighjob II (Command)",
                Description = "Lay on the ground and command your partner to perform a thighjob",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = true,
                Type = 5,
                ID = 225,
                Name = "Random other (Perform)",
                Description = "Perform a random movement of the other type",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = true,
                Type = 5,
                ID = 226,
                Name = "Random other (Command)",
                Description = "Perform a random movement of the other type",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 227,
                Name = "Submission spanking (Command)",
                Description = "SexTag.Sensually command your partner to pin you down and spank your butt",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Rough | SexTag.Spanking | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 228,
                Name = "Riding spanking (Perform)",
                Description = "Pin your partner legs and get on top to spank their butt",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Spanking | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 5,
                ID = 229,
                Name = "Riding spanking (Command)",
                Description = "SexTag.Sensually command your partner to pin you down and spank your butt",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Spanking | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 251,
                Name = "Laying Missionary I",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 252,
                Name = "Laying Missionary II",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 253,
                Name = "Laying Missionary III",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 254,
                Name = "Laying Missionary IV",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
            IsDisabled = false,
            Type = 6,
            ID = 255,
            Name = "Laying Missionary V",
            Description = "The classical missionary position.",
            Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 256,
                Name = "Side missionary",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 257,
                Name = "Leg up missionary I",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 258,
                Name = "Leg up missionary II",
                Description = "The classical missionary position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 259,
                Name = "Legtrap missionary",
                Description = "Trap your partner with your legs and have missionary sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 260,
                Name = "Piledriver missionary",
                Description = "Perform a piledriver maneuver and have missionary sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 261,
                Name = "Lifted missionary",
                Description = "Lift your partner to have missionary sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 262,
                Name = "Standing missionary",
                Description = "While standing have missionary sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 263,
                Name = "Leg crossed missionary",
                Description = "While laying, have missionary sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 264,
                Name = "Laying missionary VI",
                Description = "While laying, have missionary sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 265,
                Name = "Spreader missionary",
                Description = "While laying, have missionary sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 266,
                Name = "Reverse Piledriver missionary",
                Description = "While laying, have missionary sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 267,
                Name = "Dominant missionary",
                Description = "Enter a SexTag.dominant missionary position where you press your partner against the ground",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 268,
                Name = "Leglock missionary",
                Description = "Perform a double leglock on your partner and enter a missionary position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 269,
                Name = "Standing missionary II",
                Description = "Enter a missionary position while standing with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 270,
                Name = "Leg up missionary III",
                Description = "Enter a missionary position while picking up your partners leg",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 271,
                Name = "Leg up missionary IV",
                Description = "Enter a missionary position while picking up your partners leg",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 272,
                Name = "Tight missionary",
                Description = "Enter a very tight missionary position with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 274,
                Name = "Succubus missionary",
                Description = "Enter a very tight missionary position with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = true,
                Type = 6,
                ID = 276,
                Name = "Random missionary",
                Description = "Perform a random missionary with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 278,
                Name = "Embracing missionary",
                Description = "Embrace your partner into missionary sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 279,
                Name = "Sensual missionary",
                Description = "Get to the ground and have missionary sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 280,
                Name = "Dominant lifted missionary",
                Description = "Lift your partner to have missionary sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Futa | CharacterGender.Male,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 282,
                Name = "Atlantean missionary",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 283,
                Name = "Villain missionary",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 6,
                ID = 285,
                Name = "Deep wrestler missionary",
                Description = "Perform a wrestling move on your partner and enter a missionary position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 301,
                Name = "Doggystyle I",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 302,
                Name = "Doggystyle II",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 303,
                Name = "Doggystyle III",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 304,
                Name = "Sitting doggystyle II",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 305,
                Name = "Kneeling doggystyle",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 306,
                Name = "Prone doggystyle I",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 307,
                Name = "Prone doggystyle II",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Passive
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 308,
                Name = "Side doggystyle I",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 309,
                Name = "Side doggystyle II",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 310,
                Name = "Standing doggystyle I",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 311,
                Name = "Standing doggystyle II",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 312,
                Name = "Prone Doggystyle III",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 313,
                Name = "Prone Doggystyle IV",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 314,
                Name = "Sitting doggystyle I",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 315,
                Name = "Doggystyle IV",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 316,
                Name = "Standing doggystyle III",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 317,
                Name = "Prone Doggystyle V",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 318,
                Name = "Laying doggystyle",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 319,
                Name = "Deep doggystyle",
                Description = "Grab your partner and make them get on their knees and then penetrate them",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 320,
                Name = "Bend doggystyle",
                Description = "Grab your partner and make them bend over before penetrating them",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 321,
                Name = "Wheelbarrow doggystyle",
                Description = "Grab your partners legs and penetrate them",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 322,
                Name = "Prone Doggystyle VI",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 323,
                Name = "Prone Doggystyle VII",
                Description = "The classical doggystyle position.",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = true,
                Type = 7,
                ID = 324,
                Name = "Random doggystyle",
                Description = "Perform a random doggystyle possition with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.None
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 325,
                Name = "Lifted doggystyle",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 326,
                Name = "Villain prone doggystyle",
                Description = "Get on a kinky doggystyle position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 328,
                Name = "Wrestler standing doggystyle",
                Description = "Grab your partner and fuck them doggystyle",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 329,
                Name = "Rough standing doggystyle",
                Description = "Grab your partner and fuck them doggystyle",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 330,
                Name = "Pinned doggystyle",
                Description = "Pin your partner in a doggystyle position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 331,
                Name = "Villain standing doggystyle",
                Description = "Get behind your partner and perform kinky doggystyle",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 332,
                Name = "Wrestler doggystyle",
                Description = "Get behind your partner and perform kinky doggystyle",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 333,
                Name = "Villain lifted doggystyle",
                Description = "Grab and lift your partner for kinky sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 334,
                Name = "Sensual doggystyle",
                Description = "Perform a SexTag.sensual doggystyle sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 335,
                Name = "Trapped doggystyle",
                Description = "Get your partner into a doggystyle position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 336,
                Name = "Tight doggystyle",
                Description = "Get your partner into a doggystyle position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 7,
                ID = 337,
                Name = "Villain kneeling doggystyle",
                Description = "Get your partner into a doggystyle position",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 351,
                Name = "Hugfuck",
                Description = "Hug your partner and have sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 352,
                Name = "Reverse cowgirl",
                Description = "Make your partner ride you while not looking at you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Generic | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 353,
                Name = "Cowgirl I",
                Description = "The classic cowgirl position with your partner on top of you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 354,
                Name = "Cowgirl II",
                Description = "Your partner rides you in a classic cowgirl motion",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Generic | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 355,
                Name = "Cowgirl III",
                Description = "Your partner rides you in a classic cowgirl motion",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 356,
                Name = "Splits cowgirl I",
                Description = "Your partner rides you with their legs completely open",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 357,
                Name = "Amazon cowgirl",
                Description = "Your partner rides you while having a great deal of control",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 358,
                Name = "Forced rider I",
                Description = "You make your partner ride you, while controling the motion",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 359,
                Name = "Forced rider II",
                Description = "You make your partner ride you, while controling the motion",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 360,
                Name = "Lifted cowgirl",
                Description = "You lift your partner to have cowgirl style sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 361,
                Name = "Standing cowgirl",
                Description = "While standing you have cowgirl style sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 362,
                Name = "Reverse Cowgirl II",
                Description = "While laying you have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Rough | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 363,
                Name = "Squat cowgirl",
                Description = "While laying you have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Generic
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 364,
                Name = "Backhug fuck",
                Description = "While sitting, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Service | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 365,
                Name = "Rubbing cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Service | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 366,
                Name = "Forced rider III",
                Description = "You make your partner ride you, while controling the motion",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 367,
                Name = "Riding cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 368,
                Name = "Standing cowgirl II",
                Description = "While standing you have cowgirl style sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 369,
                Name = "Breastsmother cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 370,
                Name = "Lovers cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 371,
                Name = "Deep cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Service | SexTag.Universal | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 372,
                Name = "Kneeling lifted cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 373,
                Name = "Piledriver cowgirl",
                Description = "While laying, have cowgirl sex with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = true,
                Type = 8,
                ID = 378,
                Name = "Random cowgirl",
                Description = "Perform a random mounting style possition with your partner",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = true,
                SexTags = SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 381,
                Name = "Splits cowgirl II",
                Description = "Your partner rides you with their legs completely open",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 382,
                Name = "Lifted cowgirl II",
                Description = "Your partner rides you with their legs completely open",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 383,
                Name = "Queens riding",
                Description = "Your partner rides you with their legs completely open",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 384,
                Name = "Sensual reverse riding",
                Description = "Get on top of you partner and ride them",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Sensual | SexTag.Service | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 386,
                Name = "Villain cowgirl",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 387,
                Name = "Amazon cowgirl II",
                Description = "Pick your partner hips up and have sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = true,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 389,
                Name = "Standing cowgirl III",
                Description = "Perform standing cowgirl sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = false,
                SexTags = SexTag.Dominant | SexTag.Rough | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 390,
                Name = "Tight cowgirl",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Generic | SexTag.Universal
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 391,
                Name = "Intimate hugfuck",
                Description = "Hug your partner and have sex",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Female | CharacterGender.Futa,
                    Role = CharacterRole.Passive
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Sensual | SexTag.Service
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 392,
                Name = "Arcing riding",
                Description = "Get your partner on top of you and make them ride you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Service | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 393,
                Name = "Wrestler cowgirl",
                Description = "Grab your partner and make them ride you",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
            },
            new() {
                IsDisabled = false,
                Type = 8,
                ID = 395,
                Name = "Wrestler riding",
                Description = "Get to the ground to perform oral",
                Caster = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Active
                },
                Target = new() {
                    Cum = CharacterCumCondition.Always,
                    Gender = CharacterGender.Any,
                    Role = CharacterRole.Any
                },
                IsCommand = false,
                IsPerform = true,
                SexTags = SexTag.Dominant | SexTag.Wresting
              }
        ];

        return sexMoves;
    }

}
