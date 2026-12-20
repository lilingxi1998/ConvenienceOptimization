using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UXAssist.UI;

namespace ConvenienceOptimization
{
    // 多个便利功能合并后的唯一 BepInEx 主入口。
    // 各功能的配置控件统一集中在本插件注册的“便利性优化”UX 页签下。
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInProcess("DSPGAME.exe")]
    [BepInDependency(UXAssist.PluginInfo.PLUGIN_GUID)]
    public class ConvenienceOptimizationPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "lilingxi1998.plugin.ConvenienceOptimization";
        public const string ModName = "便利性优化";
        public const string ModVersion = "1.0.0";

        internal static ConfigEntry<bool> ItemStackMultiplierEnabled;
        internal static ConfigEntry<int> ItemStackMultiplierValue;
        internal static ConfigEntry<bool> PlanetwideMiningEnabled;
        internal static ConfigEntry<bool> IgnoreGroundSupportEnabled;

        private static ManualLogSource _log;
        private Harmony _harmony;
        private bool _itemStackApplyPending;

        internal static bool IsPlanetwideMiningEnabled =>
            PlanetwideMiningEnabled != null && PlanetwideMiningEnabled.Value;

        private void Awake()
        {
            _log = Logger;
            BindSettings();
            ItemStackMultiplierEnabled.SettingChanged += OnItemStackConfigChanged;
            ItemStackMultiplierValue.SettingChanged += OnItemStackConfigChanged;

            SettingsTab.RegisterTranslations();
            MyConfigWindow.OnUICreated += SettingsTab.Create;
            RegisterPatches();

            _log.LogInfo($"{ModName} v{ModVersion} 初始化");
        }

        private void BindSettings()
        {
            ItemStackMultiplierEnabled = Config.Bind(
                "ItemStackMultiplier",
                "Enabled",
                false,
                "启用物品堆叠倍率。" +
                "取消勾选时禁用倍率滑块并恢复游戏默认堆叠上限（建筑内仓储始终为原版单格容量）；" +
                "已设置的倍率保留在配置与滑块中，但取消勾选期间不生效（实际按 1 计算），重新勾选后按保留的倍率生效。");

            ItemStackMultiplierValue = Config.Bind(
                "ItemStackMultiplier",
                "Multiplier",
                ItemStackMultiplierFeature.DefaultMultiplier,
                new ConfigDescription(
                    "物品堆叠倍率（1-100）。玩家背包、机甲等非建筑存储使用该倍率；建筑内仓储保持原版单格容量。" +
                    "通过设置界面修改后立即生效；手动修改配置文件后需重启游戏。",
                    new AcceptableValueRange<int>(
                        ItemStackMultiplierFeature.MinMultiplier,
                        ItemStackMultiplierFeature.MaxMultiplier)));

            PlanetwideMiningEnabled = Config.Bind(
                "PlanetwideMining",
                "Enabled",
                false,
                "启用星球采矿：开启后，蓝图粘贴与手动点击的矿脉矿机（含普通采矿机和大型采矿机）附近没有可用矿脉时也可放置，生成无矿脉绑定的空矿机；" +
                "不会向蓝图写入全球矿脉参数。关闭后不能无矿空放或切换采集目标，已绑定的矿机继续采集和输出，采油保底与抽水显示修正仍生效。" +
                "开启时只有实际采矿机面板的矿种展示位提供选矿入口（总控面板不提供）：空矿机显示齿轮圆圈，已有矿时在矿种图标下显示圆形边框；" +
                "点击后在入口位置弹出矿脉九宫格（含石油，仅显示当前星球可采集的矿种；" +
                "超过9个时显示原版样式的竖向滚动条并可滚动），指向矿机矿种位或九宫格按钮时圆底与外框高亮变亮，移开或点击后恢复；" +
                "点击矿脉图标即绑定该类型全部矿脉并关闭窗口（已采出的旧产物先返还背包），点X关闭不选定。" +
                "采油逐井遵循原版衰减与保底流速；普通矿脉全部耗尽后解除绑定，保留库存，不自动绑定新矿脉。" +
                "大型采矿机首次选矿、换矿或矿液互换时，物流容量重置为当前科技上限，模式设为仓储；" +
                "换物品时返还旧库存，同矿种仅补绑矿脉时保留物流栏库存和设置。" +
                "只放宽“附近必须有矿脉”检查，其它建造检查保持原版。" +
                "抽水：仅当当前星球本身有可抽取液体（planet.waterItemId>0，水或硫酸）时，九宫格额外显示该星球的液体图标；" +
                "点击后该矿机（普通采矿机与大型采矿机均可）切换为抽水状态，按固定基础速度 1800/分钟（100% 速度时）采集该星球的液体，并正常应用采矿科技的采矿速度加成；" +
                "可再次打开九宫格切换回其它矿种。" +
                "没有可抽取液体的星球不显示液体选项。" +
                "蓝图、Shift、<> 等矿机参数操作完全保持原版（不保存抽水/矿种状态）。");

            IgnoreGroundSupportEnabled = Config.Bind(
                "IgnoreGroundSupport",
                "Enabled",
                false,
                "启用无需地基建造：手动建造与蓝图操作（含蓝图粘贴）两个模式都忽略缺少地基支撑导致的建造失败（包括水面放置）。" +
                "蓝图粘贴不因建筑缺少支撑而自动补地基；蓝图自带地基仍按原版铺设并消耗材料。碰撞、科技、物品不足、间距、地热资源等检查保持原版。" +
                "默认关闭。");
        }

        // 显式保留补丁注册顺序：星球采矿和无需地基会同时处理建造检查。
        private void RegisterPatches()
        {
            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll(typeof(ConvenienceOptimizationPlugin));

            _harmony.PatchAll(typeof(ItemStackStoragePatches));
            _harmony.PatchAll(typeof(ItemStackDispenserPatch));
            _harmony.PatchAll(typeof(ItemStackStorageImportPatch));
            _harmony.PatchAll(typeof(ItemStackPlayerImportPatch));
            _harmony.PatchAll(typeof(ItemStackDeliveryImportPatch));

            _harmony.PatchAll(typeof(PlanetwideMiningBlueprintPastePatch));
            _harmony.PatchAll(typeof(PlanetwideMiningManualVeinlessPatch));
            // 已绑定矿机的生产和显示修正始终注册；开关只控制新建空放和选矿操作。
            _harmony.PatchAll(typeof(MinerOilPatch));
            _harmony.PatchAll(typeof(OilBindingMigration));

            _harmony.PatchAll(typeof(MinerVeinUIMinerWindowOpenPatch));
            if (MinerVeinPanelButtons.HasMinerChangeMethod)
            {
                _harmony.PatchAll(typeof(MinerVeinUIMinerWindowChangePatch));
            }
            _harmony.PatchAll(typeof(MinerVeinUIMinerWindowUpdatePatch));
            _harmony.PatchAll(typeof(MinerVeinUIVeinCollectorOpenPatch));
            _harmony.PatchAll(typeof(MinerVeinUIVeinCollectorChangePatch));
            _harmony.PatchAll(typeof(MinerVeinUIVeinCollectorUpdatePatch));
            _harmony.PatchAll(typeof(MinerWaterAdvancedMinerEntryPatch));

            _harmony.PatchAll(typeof(IgnoreGroundManualPatch));
            _harmony.PatchAll(typeof(IgnoreGroundBlueprintPatch));
        }

        internal static void LogMigration(int count) => _log?.LogInfo($"本工厂已迁移 {count} 台原油矿机为 Oil，请另存后再卸载。");

        internal static void LogWarning(string message)
        {
            _log?.LogWarning(message);
        }

        internal static void LogError(string message)
        {
            _log?.LogError(message);
        }

        // 只限制日志，不阻止下次刷新；避免重复构造异常堆栈字符串。
        internal static void LogErrorOnce(ref bool logged, string context, Exception ex)
        {
            if (logged)
            {
                return;
            }
            logged = true;
            LogError(context + ": " + ex);
        }

        private void OnItemStackConfigChanged(object sender, EventArgs args)
        {
            if (ReferenceEquals(sender, ItemStackMultiplierEnabled))
            {
                SettingsTab.SetSliderEnabled(ItemStackMultiplierEnabled.Value);
            }

            SettingsTab.RefreshSliderFill();
            // 控件立即更新，实际容量仍在 Update 中合并应用。
            _itemStackApplyPending = true;
        }

        private void Update()
        {
            if (!_itemStackApplyPending)
            {
                return;
            }

            _itemStackApplyPending = false;
            ApplyItemStackMultiplier();
        }

        private void OnDestroy()
        {
            if (ItemStackMultiplierEnabled != null)
            {
                ItemStackMultiplierEnabled.SettingChanged -= OnItemStackConfigChanged;
            }

            if (ItemStackMultiplierValue != null)
            {
                ItemStackMultiplierValue.SettingChanged -= OnItemStackConfigChanged;
            }

            MyConfigWindow.OnUICreated -= SettingsTab.Create;
            SettingsTab.Clear();
            _harmony?.UnpatchSelf();
            _harmony = null;
            _log = null;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(StorageComponent), nameof(StorageComponent.LoadStatic))]
        public static void LoadStaticPostfix()
        {
            if (!ItemStackMultiplierFeature.HasBaseSizes)
            {
                ApplyItemStackMultiplier();
            }
        }

        private static void ApplyItemStackMultiplier()
        {
            try
            {
                if (LDB.items == null || LDB.items.dataArray == null)
                {
                    return;
                }

                bool enabled = ItemStackMultiplierEnabled != null && ItemStackMultiplierEnabled.Value;
                int configuredMultiplier = ItemStackMultiplierValue != null
                    ? ItemStackMultiplierValue.Value
                    : ItemStackMultiplierFeature.DefaultMultiplier;
                int multiplier = enabled
                    ? ItemStackMultiplierFeature.ClampMultiplier(configuredMultiplier)
                    : ItemStackMultiplierFeature.MinMultiplier;

                int changedCount = ItemStackMultiplierFeature.Apply(LDB.items, multiplier);
                if (changedCount > 0)
                {
                    RefreshItemSignature();
                }

                ItemStackMultiplierFeature.RefreshPlayerStorages();
                _log?.LogInfo($"Item stack multiplier applied: enabled={enabled}, multiplier={multiplier}, changedItems={changedCount}.");
            }
            catch (Exception ex)
            {
                _log?.LogError($"Failed to apply item stack multiplier: {ex}");
            }
        }

        // 堆叠上限属于原型签名；签名更新失败也要继续刷新玩家仓储。
        private static void RefreshItemSignature()
        {
            try
            {
                LDB.items.Signature = ProtoSignature_0_10_30_3100.CalculateSignature(LDB.items);
            }
            catch (Exception ex)
            {
                _log?.LogWarning($"Failed to update item proto signature: {ex}");
            }
        }
    }
}
