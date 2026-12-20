using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ConvenienceOptimization
{
    // 无矿空放：`BuildTool_BlueprintPaste.CheckBuildConditions`（蓝图粘贴）和
    // `BuildTool_Click.CheckBuildConditions`（手动点击）的 veinMiner 矿机块末尾都有同一处判断：
    // `prebuildData.paramCount == 0` → `buildPreview.condition = NeedResource` 并 `continue`。
    // 这里只在该判断的 brtrue 之前插入一次帮助方法调用，把“paramCount 是否非 0”变成
    // “paramCount 非 0，或开关开启时允许无矿脉放置”；原 branch 指令、目标以及后面的
    // 其它原版检查全部保持原样（含 oilMiner 分支的 NeedResource）。
    // 只在唯一匹配时改写；匹配不到或多于一处时原样返回，退回原版行为。
    internal static class PlanetwideMiningVeinlessTranspiler
    {
        internal static IEnumerable<CodeInstruction> Apply(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            // 三个成员都在当前游戏程序集中存在（原版即为 public / 本类 internal）。
            // 用直接反射查找，避免依赖 Harmony 的 AccessTools 静态初始化。
            const BindingFlags instanceFieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo paramCountField = typeof(PrebuildData).GetField(nameof(PrebuildData.paramCount), instanceFieldFlags);
            FieldInfo conditionField = typeof(BuildPreview).GetField(nameof(BuildPreview.condition), instanceFieldFlags);
            MethodInfo shouldAllowMethod = typeof(PlanetwideMiningFeature).GetMethod(
                nameof(PlanetwideMiningFeature.ShouldAllowVeinlessMiner),
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (paramCountField == null || conditionField == null || shouldAllowMethod == null)
            {
                return list;
            }

            int matchIndex = -1;
            int matchCount = 0;
            for (int i = 0; i + 4 < list.Count; i++)
            {
                if (!IsVeinlessNeedResourceCheck(list, i, paramCountField, conditionField))
                {
                    continue;
                }
                matchIndex = i;
                matchCount++;
            }
            if (matchCount != 1)
            {
                return list;
            }

            // 栈原为 [prebuildData.paramCount]；克隆 ldloc preview 后调用
            // ShouldAllowVeinlessMiner(int, BuildPreview)，得到 brtrue 需要的 bool。
            // 不复制 labels/blocks：标签仍留在原 ldfld 和原 branch 上。
            CodeInstruction previewLoad = list[matchIndex + 2];
            list.InsertRange(matchIndex + 1, new[]
            {
                new CodeInstruction(previewLoad.opcode, previewLoad.operand),
                new CodeInstruction(OpCodes.Call, shouldAllowMethod),
            });
            return list;
        }

        // 精确匹配（必须连续）：ldfld PrebuildData::paramCount; brtrue(.s);
        // ldloc(.s) [BuildPreview]; ldc.i4(.s) 26; stfld BuildPreview::condition。
        // oilMiner 分支的 stfld paramCount / br.s / ldc.i4.s 26 序列不满足此形状，不会被命中。
        private static bool IsVeinlessNeedResourceCheck(
            List<CodeInstruction> list,
            int index,
            FieldInfo paramCountField,
            FieldInfo conditionField)
        {
            CodeInstruction paramCountLoad = list[index];
            if (paramCountLoad.opcode != OpCodes.Ldfld || !Equals(paramCountLoad.operand, paramCountField))
            {
                return false;
            }

            OpCode branch = list[index + 1].opcode;
            if (branch != OpCodes.Brtrue && branch != OpCodes.Brtrue_S)
            {
                return false;
            }

            CodeInstruction previewLoad = list[index + 2];
            if (previewLoad.opcode != OpCodes.Ldloc && previewLoad.opcode != OpCodes.Ldloc_S)
            {
                return false;
            }
            LocalVariableInfo previewLocal = previewLoad.operand as LocalVariableInfo;
            if (previewLocal == null || previewLocal.LocalType != typeof(BuildPreview))
            {
                return false;
            }

            CodeInstruction needResourceLoad = list[index + 3];
            if (needResourceLoad.opcode != OpCodes.Ldc_I4 && needResourceLoad.opcode != OpCodes.Ldc_I4_S)
            {
                return false;
            }
            if (!needResourceLoad.LoadsConstant((int)EBuildCondition.NeedResource))
            {
                return false;
            }

            CodeInstruction conditionStore = list[index + 4];
            return conditionStore.opcode == OpCodes.Stfld && Equals(conditionStore.operand, conditionField);
        }
    }

    [HarmonyPatch(typeof(BuildTool_BlueprintPaste), nameof(BuildTool_BlueprintPaste.CheckBuildConditions))]
    internal static class PlanetwideMiningBlueprintPastePatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PlanetwideMiningVeinlessTranspiler.Apply(instructions);
        }
    }

    [HarmonyPatch(typeof(BuildTool_Click), nameof(BuildTool_Click.CheckBuildConditions))]
    internal static class PlanetwideMiningManualVeinlessPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return PlanetwideMiningVeinlessTranspiler.Apply(instructions);
        }
    }
}
