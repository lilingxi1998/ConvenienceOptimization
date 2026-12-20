using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ConvenienceOptimization
{
    [HarmonyPatch(typeof(BuildTool_Click), nameof(BuildTool_Click.CheckBuildConditions))]
    internal static class IgnoreGroundManualPatch
    {
        // 与 stfld 使用相同的两个栈参数；开启时保留预览原有条件，包括其它错误。
        private static void WriteGroundCondition(BuildPreview preview, EBuildCondition condition)
        {
            if (!IgnoreGroundCommon.IsEnabled) preview.condition = condition;
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            const int expected = 3;
            var code = new List<CodeInstruction>(instructions);
            var sites = new List<int>(expected);
            var write = typeof(IgnoreGroundManualPatch).GetMethod(nameof(WriteGroundCondition),
                BindingFlags.NonPublic | BindingFlags.Static);
            for (int i = 2; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Stfld || !(code[i].operand is FieldInfo field)
                    || field.DeclaringType != typeof(BuildPreview) || field.Name != nameof(BuildPreview.condition)
                    || !code[i - 1].LoadsConstant((int)EBuildCondition.NeedGround)) continue;

                // 第二处预览加载本身是跳转目标，保留它；常量和写入不允许其它入口。
                var load = code[i - 2];
                if ((load.opcode != OpCodes.Ldloc && load.opcode != OpCodes.Ldloc_S)
                    || !(load.operand is LocalVariableInfo local) || local.LocalType != typeof(BuildPreview)
                    || !InstructionSafety.IsStraightLine(code[i - 1]) || !InstructionSafety.IsStraightLine(code[i]))
                {
                    sites.Clear();
                    break;
                }
                sites.Add(i);
            }
            if (write == null || sites.Count != expected)
            {
                ConvenienceOptimizationPlugin.LogWarning("无需地基建造：手动地基检查结构不匹配，保留原版判定。");
                return code;
            }
            // 不改原分支、后续检查、提示、光标和返回值。
            foreach (int i in sites) code[i] = new CodeInstruction(OpCodes.Call, write);
            return code;
        }
    }
}
