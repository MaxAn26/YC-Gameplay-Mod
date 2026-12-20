using BaseMod.Core;
using BaseMod.Core.Extensions;
using Il2Cpp;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;
using YC.GameTrainerMod;

[assembly: HarmonyDontPatchAll]
[assembly: MelonInfo(typeof(Core), ModInfo.MOD_NAME, ModInfo.MOD_VERSION, ModInfo.MOD_DEVELOPER, ModInfo.MOD_URL)]
[assembly: MelonGame(ModInfo.GAME_DEVELOPER, ModInfo.GAME_NAME)]

namespace YC.GameTrainerMod;
public class Core : MelonMod
{
    private bool CanRunTrainer => SceneManager.GetActiveScene().buildIndex >= 2 
        && Zessentials.Instance is not null 
        && Zessentials.Instance.battleManager is not null
        && Zessentials.Instance.battleManager.isInBattle == false;

    private bool _isPatched = false;

    public override void OnInitializeMelon()
    {
        base.OnInitializeMelon();

        ModLogger.LogInfo($"Mod {ModInfo.MOD_GUID} is loaded!");
    }

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        if (!_isPatched && buildIndex >= 2)
        {
            HarmonyInstance.PatchAll();
            _isPatched = true;
            
            ModLogger.LogDebug("Patch applied");
        }

        _guiAltVisible = false;
        _guiCtrlVisible = false;
        _guiShiftVisible = false;

        base.OnSceneWasLoaded(buildIndex, sceneName);
    }

    public override void OnLateUpdate()
    {
        if (CanRunTrainer)
        {
            TrainerOnUpdate();
        }

        base.OnLateUpdate();
    }

    public override void OnGUI()
    {
        if (CanRunTrainer)
        { 
            TrainerOnGUI(); 
        }

        base.OnGUI();
    }

    private void WriteConsole(string message)
    {
        Il2Cpp.Console console = Zessentials.Instance.gameObject.GetComponentWithCast<Il2Cpp.Console>();
        console?.ConsoleWrite(message);
    }

    private void TrainerOnUpdate()
    {
        if (!CanRunTrainer)
        {
            return;
        }

        if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
        {
            if (Input.GetKeyDown(KeyCode.F1))
            {
                _guiAltVisible = !_guiAltVisible;
                _guiCtrlVisible = false;
                _guiShiftVisible = false;
            }

            if (_guiAltVisible)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    OpenAllWeapons();
                }

                if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    OpenAllTrinkets();
                }

                if (Input.GetKeyDown(KeyCode.Alpha3))
                {
                    AddManuals();
                }

                if (Input.GetKeyDown(KeyCode.Alpha4))
                {
                    AddAllClothes();
                }
            }
        }

        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
        {
            if (Input.GetKeyDown(KeyCode.F1))
            {
                _guiCtrlVisible = !_guiCtrlVisible;
                _guiAltVisible = false;
                _guiShiftVisible = false;
            }

            if (_guiCtrlVisible)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    AddCredits();
                }

                if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    AddCombatPoints();
                }

                if (Input.GetKeyDown(KeyCode.Alpha3))
                {
                    AddEroPoints();
                }

                if (Input.GetKeyDown(KeyCode.Alpha4))
                {
                    AddScrollsAndStones();
                }

                if (Input.GetKeyDown(KeyCode.Alpha5))
                {
                    AddTonics();
                }
            }
        }

        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
        {
            if (Input.GetKeyDown(KeyCode.F1))
            {
                _guiShiftVisible = !_guiShiftVisible;
                _guiCtrlVisible = false;
                _guiAltVisible = false;
            }

            if (_guiShiftVisible)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                {
                    UpLevelToMax();
                }

                if (Input.GetKeyDown(KeyCode.Alpha2))
                {
                    SwitchGodMod();
                }
            }
        }
    }

    private void TrainerOnGUI()
    {
        if (!CanRunTrainer)
        {
            return;
        }
        float x = Screen.width - 260f;

        if (!_guiAltVisible && !_guiCtrlVisible && !_guiShiftVisible)
        {
            GUI.Label(new Rect(x, 10f, 250f, 20f), "Alt + F1: Show Trainer menu for Alt key");
            GUI.Label(new Rect(x, 30f, 250f, 20f), "Ctrl + F1: Show Trainer menu for Control key");
            GUI.Label(new Rect(x, 50f, 250f, 20f), "Shift + F1: Show Trainer menu for Shift key");
            return;
        }
        
        if (_guiAltVisible)
        {
            GUI.Label(new Rect(x, 10f, 250f, 20f), "Alt + F1: Hide");
            GUI.Label(new Rect(x, 30f, 250f, 20f), "Alt + 1: Open all weapons");
            GUI.Label(new Rect(x, 50f, 250f, 20f), "Alt + 2: Open all trinkets");
            GUI.Label(new Rect(x, 70f, 250f, 20f), "Alt + 3: Add all manuals");
            GUI.Label(new Rect(x, 90f, 250f, 20f), "Alt + 4: Add all clothes");
        }

        if (_guiCtrlVisible)
        {
            GUI.Label(new Rect(x, 10f, 250f, 20f), "Ctrl + F1: Hide");
            GUI.Label(new Rect(x, 30f, 250f, 20f), "Ctrl + 1: Add 100.000 credits");
            GUI.Label(new Rect(x, 50f, 250f, 20f), "Ctrl + 2: Add 100 Combat talent points");
            GUI.Label(new Rect(x, 70f, 250f, 20f), "Ctrl + 3: Add 100 Ero talent points");
            GUI.Label(new Rect(x, 90f, 250f, 20f), "Ctrl + 6: Add all scrolls & stones (x100)");
            GUI.Label(new Rect(x, 110f, 250f, 20f), "Ctrl + 7: Add all tonics (x100)");
        }

        if (_guiShiftVisible)
        {
            GUI.Label(new Rect(x, 10f, 250f, 20f), "Shift + F1: Hide");
            GUI.Label(new Rect(x, 30f, 250f, 20f), "Shift + Num 1: Up character level to max");
            GUI.Label(new Rect(x, 50f, 250f, 20f), $"Shift + Num 2: God Mode {(IsGodMode ? "Enabled" : "Disabled")}");
        }
    }

    #region Alt methods
    private bool _guiAltVisible = false;

    private void OpenAllWeapons()
    {
        try
        {
            CombatHolder combatHolder = Zessentials.Instance.gameObject.GetComponentWithCast<CombatHolder>();
            if (combatHolder is null)
            {
                return;
            }

            foreach (InventoryItem item in CharacterDataa.Instance.inventory.items)
            {
                if (item.itemType is 1 && !item.itemName.Equals("Nothing") && !item.itemName.Equals("Unarmed"))
                {
                    if (item.quality < 4)
                    {
                        for (int i = item.quality; i <= 4; i++)
                        {
                            CharacterDataa.Instance.inventory.UpgradeItemQualityById(item.id);
                        }
                    }
                }
            }

            List<CombatWeapon> newWeapons = [.. combatHolder.weapons];
            newWeapons = [.. newWeapons.OrderBy(w => w.itemName)];

            foreach (CombatWeapon newWeapon in newWeapons)
            {
                if (!CharacterDataa.Instance.inventory.HasItem(newWeapon.itemName))
                {
                    ModLogger.LogInfo($"Add weapon: {newWeapon.itemName}");
                    CharacterDataa.Instance.inventory.AddItem(newWeapon.itemName, newWeapon.itemType, 1, 4, newWeapon.itemPrice);
                }
            }

            WriteConsole("All weapons was opened and upgraded");
        }
        catch (Exception e)
        {
            ModLogger.LogError(e);
        }
    }

    private void OpenAllTrinkets()
    {
        try
        {
            CombatHolder combatHolder = Zessentials.Instance.gameObject.GetComponentWithCast<CombatHolder>();
            if (combatHolder is null)
            {
                return;
            }

            foreach (InventoryItem item in CharacterDataa.Instance.inventory.items)
            {
                if (item.itemType is 7 && !item.itemName.Equals("Nothing") && !item.itemName.Equals("Unarmed"))
                {
                    if (item.quality < 4)
                    {
                        for (int i = item.quality; i <= 4; i++)
                        {
                            CharacterDataa.Instance.inventory.UpgradeItemQualityById(item.id);
                        }
                    }
                }
            }

            List<CombatTrinket> newTrinkets = [.. combatHolder.trinkets];
            newTrinkets = [.. newTrinkets.OrderBy(t => t.itemName)];

            foreach (CombatTrinket newTrinket in newTrinkets)
            {
                if (!CharacterDataa.Instance.inventory.HasItem(newTrinket.itemName))
                {
                    ModLogger.LogInfo($"Add trinket: {newTrinket.itemName}");
                    CharacterDataa.Instance.inventory.AddItem(newTrinket.itemName, newTrinket.itemType, 1, 4, newTrinket.itemPrice);
                }
            }

            WriteConsole("All trinkets was opened and upgraded");
        }
        catch (Exception e)
        {
            ModLogger.LogError(e);
        }
    }

    private void AddManuals()
    {
        try
        {
            CombatHolder combatHolder = Zessentials.Instance.gameObject.GetComponentWithCast<CombatHolder>();
            if (combatHolder is null)
            {
                return;
            }

            List<CombatConsumable> consumables = [.. combatHolder.consumables];
            consumables = [.. consumables.Where(c => c.itemType == 4).OrderBy(c => c.itemName)];

            foreach (CombatConsumable consumable in consumables)
            {
                if (!consumable.itemName.Equals("Sex databook") && !IsKnownManual(consumable))
                {
                    ModLogger.LogInfo($"Add consumable: {consumable.itemName}");
                    CharacterDataa.Instance.inventory.AddItem(consumable.itemName, consumable.itemType, 1, consumable.itemQuality, consumable.itemPrice);
                }
            }

            WriteConsole("All manuals was added in your Inventory");
        }
        catch (Exception e)
        {
            ModLogger.LogError(e);
        }

        static bool IsKnownManual(CombatItem item)
        {
            CombatInventory inventory = CharacterDataa.Instance.inventory;
            CharacterDataa.StatusDATA statusData = CharacterDataa.Instance.statusDATA;

            if (string.IsNullOrWhiteSpace(item.itemName))
            {
                return false;
            }

            if (inventory.HasItem(item.itemName)
                || statusData.unlockedStandingAbilities.Contains(item.itemName) 
                || statusData.unlockedGrappledAbilities.Contains(item.itemName))
            {
                return true;
            }

            return false;
        }
    }

    private void AddAllClothes()
    {
        try
        {
            var mainObj = GameObject.Find("MainScript");
            if (mainObj is null || !mainObj.TryGetComponentWithCast(out CastleHub castleHub))
            {
                WriteConsole("This option available only in Zantlaha (Hub) area");
                return;
            }
            Shop shop = castleHub.shop;

            CharacterDataa.StatusDATA statusData = CharacterDataa.Instance.statusDATA;
            int cnt = 0;
            foreach (int item in shop.DefaultItems)
            {
                if (!statusData.UnlockedItems.Contains(item))
                {
                    statusData.UnlockedItems.Add(item);
                    cnt++;
                }
            }
            
            foreach (int item in shop.ShopItems)
            {
                if (!statusData.UnlockedItems.Contains(item))
                {
                    shop.ItemID = item;
                    shop.BuyClothing();
                    cnt++;
                }
            }

            WriteConsole($"Add {cnt} ids");
        }
        catch (Exception e) {
            ModLogger.LogError(e);
        }
    }
    #endregion

    #region Control methods
    private bool _guiCtrlVisible = false;

    private void AddCredits()
    {
        CharacterDataa.Instance.credits += 100000;
        WriteConsole("Add 100 000 credits");
    }

    private void AddCombatPoints()
    {
        CharacterDataa.Instance.statusDATA.freeCombatTalentPoints += 100;
        WriteConsole( "Add 100 combat talent points" );
    }

    private void AddEroPoints()
    {
        CharacterDataa.Instance.statusDATA.freeEroTalentPoints += 100;
        WriteConsole( "Add 100 ero talent points" );
    }

    private void AddScrollsAndStones()
    {
        try
        {
            CombatHolder combatHolder = Zessentials.Instance.gameObject.GetComponentWithCast<CombatHolder>();
            if (combatHolder is null)
            {
                return;
            }

            List<CombatConsumable> consumables = [.. combatHolder.consumables];
            consumables = [.. consumables.Where(c => c.itemType == 6).OrderBy(c => c.itemName)];

            foreach (CombatConsumable consumable in consumables)
            {
                ModLogger.LogInfo($"Add consumable: {consumable.itemName} x100");
                CharacterDataa.Instance.inventory.AddItem(consumable.itemName, consumable.itemType, 100, consumable.itemQuality, consumable.itemPrice);
            }

            List<CombatItem> questItems = [.. combatHolder.questItems];
            foreach (CombatItem questItem in questItems)
            {
                if (!questItem.itemName.Equals("Credits"))
                {
                    ModLogger.LogInfo($"Add consumable: {questItem.itemName} x100");
                    CharacterDataa.Instance.inventory.AddItem(questItem.itemName, questItem.itemType, 100, questItem.itemQuality, questItem.itemPrice);
                }
            }

            WriteConsole("All scrolls and stones was added in your Inventory");
        }
        catch (Exception e)
        {
            ModLogger.LogError(e);
        }
    }

    private void AddTonics()
    {
        try
        {
            CombatHolder combatHolder = Zessentials.Instance.gameObject.GetComponentWithCast<CombatHolder>();
            if (combatHolder is null)
            {
                return;
            }

            List<CombatConsumable> consumables = [.. combatHolder.consumables];
            consumables = [.. consumables.Where(c => c.itemType == 3).OrderBy(c => c.itemName)];

            foreach (CombatConsumable consumable in consumables)
            {
                ModLogger.LogInfo($"Add consumable: {consumable.itemName} x100");
                CharacterDataa.Instance.inventory.AddItem(consumable.itemName, consumable.itemType, 100, consumable.itemQuality, consumable.itemPrice);
            }

            WriteConsole("All tonics was added in your Inventory");
        }
        catch (Exception e)
        {
            ModLogger.LogError(e);
        }
    }
    #endregion Control methods

    #region Shift methods
    private bool _guiShiftVisible = false;

    private void UpLevelToMax()
    {
        try
        {
            Zessentials zessentials = Zessentials.Instance;

            if (CharacterDataa.Instance.characterLevel >= Zessentials.currentMaxLevel)
            {
                return;
            }

            while (CharacterDataa.Instance.characterLevel < Zessentials.currentMaxLevel)
            {
                int req = CombatExperienceManager.CalculateXPRequiredForLevel(CharacterDataa.Instance.characterLevel + 1);
                if (CombatExperienceManager.AddExperience(req + 10, false))
                {
                    Zessentials.Instance.battleManager.characterPlayer.LevelUp();
                }
            }

            WriteConsole($"Your level was increased till: {CharacterDataa.Instance.characterLevel}");
        }
        catch (Exception e)
        {
            ModLogger.LogError(e);
        }
    }

    internal static bool IsGodMode = false;
    private void SwitchGodMod()
    {
        IsGodMode = !IsGodMode;
        WriteConsole($"God Mode: {(IsGodMode ? "Activated" : "Deactivated")}");
    }
    #endregion Shift methods
}
